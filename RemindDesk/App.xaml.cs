using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;
using RemindDesk.Models;
using RemindDesk.Services;

namespace RemindDesk
{
    public partial class App : Application
    {
        private const string MutexName = "Local\\RemindDesk.Application";
        private const string ShowEventName = "Local\\RemindDesk.ShowMain";
        private readonly SettingsService settingsService = new SettingsService();
        private readonly ReminderStore reminderStore = new ReminderStore();
        private readonly ReminderEngine reminderEngine = new ReminderEngine();
        private readonly List<Reminder> reminders = new List<Reminder>();
        private Mutex instanceMutex;
        private EventWaitHandle showEvent;
        private Thread showEventThread;
        private DispatcherTimer scheduler;
        private DispatcherTimer desktopAvailabilityTimer;
        private TrayIconService trayIcon;
        private MainWindow mainWindow;
        private NotificationWindow notificationWindow;
        private List<Reminder> activeReminders = new List<Reminder>();
        private List<Reminder> alertingReminders = new List<Reminder>();
        private bool showingActiveRemindersOnDemand;
        private bool sessionLocked;
        private bool pendingNotificationWindow;
        private bool pendingNotificationOnDemand;
        private bool exiting;

        public AppSettings Settings { get; private set; }

        public IReadOnlyList<Reminder> Reminders
        {
            get { return reminders; }
        }

        public IReadOnlyList<Reminder> ActiveReminders
        {
            get { return activeReminders; }
        }

        protected override void OnStartup(StartupEventArgs e)
        {
            SmoothScrolling.SmoothScrollService.Initialize();
            base.OnStartup(e);
            bool created;
            instanceMutex = new Mutex(true, MutexName, out created);
            if (!created)
            {
                SignalExistingInstance();
                Shutdown();
                return;
            }

            Settings = settingsService.Load();
            ThemeService.Apply(Settings.Theme);
            StartupService.Apply(Settings.StartWithWindows);
            try
            {
                reminders.AddRange(reminderStore.Load());
            }
            catch
            {
                ConfirmationWindow.ShowMessage(MainWindow, "RemindDesk", "The saved reminders could not be opened.\n\nRemindDesk will start with an empty list.");
            }

            mainWindow = new MainWindow(this);
            notificationWindow = new NotificationWindow(this);
            try
            {
                trayIcon = new TrayIconService(SignalExistingInstance, ShowNewReminder, ShowActiveReminders, ExitApplication);
            }
            catch (Exception ex)
            {
                ConfirmationWindow.ShowMessage(MainWindow, "RemindDesk", "The notification area icon could not be started.\n\n" + ex.Message);
                mainWindow.AllowClose();
                notificationWindow.AllowClose();
                Shutdown();
                return;
            }
            StartShowEventListener();
            SystemEvents.SessionSwitch += SystemEvents_SessionSwitch;
            desktopAvailabilityTimer = new DispatcherTimer(DispatcherPriority.Normal) { Interval = TimeSpan.FromSeconds(1) };
            desktopAvailabilityTimer.Tick += delegate { TryShowPendingNotification(); };
            scheduler = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(15) };
            scheduler.Tick += delegate { EvaluateReminders(); };
            scheduler.Start();
            EvaluateReminders();

            bool startupLaunch = e.Args.Any(arg => string.Equals(arg, "--startup", StringComparison.OrdinalIgnoreCase));
            if (!startupLaunch) ShowMainWindow();
        }

        public void ShowMainWindow()
        {
            if (exiting) return;
            Dispatcher.BeginInvoke(new Action(delegate
            {
                mainWindow.RestoreFromTray();
            }));
        }

        public void ShowNewReminder()
        {
            Dispatcher.BeginInvoke(new Action(delegate
            {
                ReminderEditorWindow editor = new ReminderEditorWindow(this, null);
                if (mainWindow.IsVisible) editor.Owner = mainWindow;
                if (editor.ShowDialog() == true && editor.Result != null) AddReminder(editor.Result);
            }));
        }

        public void EditReminder(Reminder reminder)
        {
            if (reminder == null) return;
            ReminderEditorWindow editor = new ReminderEditorWindow(this, reminder);
            if (mainWindow.IsVisible) editor.Owner = mainWindow;
            if (editor.ShowDialog() != true || editor.Result == null) return;
            CopyReminder(editor.Result, reminder);
            SaveReminders();
            EvaluateReminders();
        }

        public void DeleteReminder(Reminder reminder)
        {
            if (reminder == null) return;
            reminders.Remove(reminder);
            SaveReminders();
            EvaluateReminders();
        }

        public void SnoozeReminder(Reminder reminder, int minutes)
        {
            if (reminder == null) return;
            reminderEngine.Snooze(reminder, DateTime.Now.AddMinutes(minutes));
            showingActiveRemindersOnDemand = false;
            SaveReminders();
            EvaluateReminders();
        }

        public void DismissReminder(Reminder reminder)
        {
            if (reminder == null) return;
            bool remove = reminderEngine.Dismiss(reminder, DateTime.Now);
            if (remove) reminders.Remove(reminder);
            SaveReminders();
            EvaluateReminders();
        }

        public void SetTheme(ThemeMode mode)
        {
            Settings.Theme = mode;
            ThemeService.Apply(mode);
            SaveSettings();
            mainWindow.RefreshSettings();
        }

        public bool SetStartWithWindows(bool enabled)
        {
            if (!StartupService.Apply(enabled)) return false;
            Settings.StartWithWindows = enabled;
            SaveSettings();
            return true;
        }

        public void SetAutomaticPopup(bool enabled)
        {
            Settings.ShowReminderWindowAutomatically = enabled;
            SaveSettings();
        }

        public void SaveDefaults(int hour, int minute, int snoozeMinutes)
        {
            Settings.DefaultHour = hour;
            Settings.DefaultMinute = minute;
            Settings.DefaultSnoozeMinutes = snoozeMinutes;
            SaveSettings();
        }

        public void ExportReminders(string path)
        {
            reminderStore.Export(path, reminders);
        }

        public int ImportReminders(string path)
        {
            List<Reminder> imported = reminderStore.Import(path);
            int changed = 0;
            foreach (Reminder incoming in imported)
            {
                Reminder existing = reminders.FirstOrDefault(item => string.Equals(item.Id, incoming.Id, StringComparison.OrdinalIgnoreCase));
                if (existing == null)
                {
                    reminders.Add(incoming);
                }
                else
                {
                    CopyReminder(incoming, existing);
                }
                changed++;
            }
            SaveReminders();
            EvaluateReminders();
            return changed;
        }

        public void SaveSettings()
        {
            settingsService.Save(Settings);
        }

        public void ShowActiveReminders()
        {
            Dispatcher.BeginInvoke(new Action(delegate
            {
                EvaluateReminders();
                if (activeReminders.Count == 0) return;
                showingActiveRemindersOnDemand = true;
                notificationWindow.SetReminders(activeReminders);
                notificationWindow.ShowInFront();
            }));
        }

        public void ExitApplication()
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.BeginInvoke(new Action(ExitApplication));
                return;
            }
            if (exiting) return;
            exiting = true;
            if (scheduler != null) scheduler.Stop();
            if (desktopAvailabilityTimer != null) desktopAvailabilityTimer.Stop();
            SystemEvents.SessionSwitch -= SystemEvents_SessionSwitch;
            WindowPlacementService.Save(mainWindow, Settings.MainWindow);
            WindowPlacementService.Save(notificationWindow, Settings.NotificationWindow);
            SaveSettings();
            if (notificationWindow != null) notificationWindow.AllowClose();
            if (mainWindow != null) mainWindow.AllowClose();
            if (trayIcon != null) trayIcon.Dispose();
            if (showEvent != null) showEvent.Set();
            Shutdown();
        }

        protected override void OnExit(ExitEventArgs e)
        {
            exiting = true;
            SystemEvents.SessionSwitch -= SystemEvents_SessionSwitch;
            if (showEvent != null) showEvent.Dispose();
            if (instanceMutex != null) instanceMutex.Dispose();
            base.OnExit(e);
        }

        private void AddReminder(Reminder reminder)
        {
            EnsureAnchor(reminder);
            reminders.Add(reminder);
            SaveReminders();
            EvaluateReminders();
            mainWindow.SelectReminder(reminder);
        }

        private void EvaluateReminders()
        {
            ReminderEvaluation evaluation = reminderEngine.Evaluate(reminders, DateTime.Now);
            activeReminders = evaluation.ActiveReminders;
            alertingReminders = evaluation.AlertingReminders;
            if (evaluation.Changed) SaveReminders();
            if (trayIcon != null) trayIcon.UpdateCount(activeReminders.Count);
            if (mainWindow != null) mainWindow.RefreshReminders();

            bool shouldShowAutomatically = evaluation.ShouldShowWindow && Settings.ShowReminderWindowAutomatically && alertingReminders.Count > 0;
            if (shouldShowAutomatically)
            {
                pendingNotificationWindow = true;
                pendingNotificationOnDemand = false;
            }

            if (DesktopUnavailable())
            {
                if (notificationWindow != null && notificationWindow.IsVisible)
                {
                    pendingNotificationWindow = true;
                    pendingNotificationOnDemand = showingActiveRemindersOnDemand;
                    notificationWindow.Hide();
                }
                if (pendingNotificationWindow && desktopAvailabilityTimer != null) desktopAvailabilityTimer.Start();
                return;
            }

            if (notificationWindow != null && notificationWindow.IsVisible)
            {
                IReadOnlyList<Reminder> visibleReminders = showingActiveRemindersOnDemand ? activeReminders : alertingReminders;
                if (visibleReminders.Count == 0) notificationWindow.Hide();
                else notificationWindow.SetReminders(visibleReminders);
            }
            TryShowPendingNotification();
        }

        private bool DesktopUnavailable()
        {
            return sessionLocked || DesktopAvailabilityService.IsScreenSaverRunning();
        }

        private void TryShowPendingNotification()
        {
            if (!pendingNotificationWindow || DesktopUnavailable()) return;
            IReadOnlyList<Reminder> remindersToShow = pendingNotificationOnDemand ? activeReminders : alertingReminders;
            pendingNotificationWindow = false;
            if (desktopAvailabilityTimer != null) desktopAvailabilityTimer.Stop();
            if (remindersToShow.Count == 0) return;
            showingActiveRemindersOnDemand = pendingNotificationOnDemand;
            notificationWindow.SetReminders(remindersToShow);
            notificationWindow.ShowInFront();
            notificationWindow.RefreshRendering();
        }

        private void SystemEvents_SessionSwitch(object sender, SessionSwitchEventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(delegate
            {
                if (e.Reason == SessionSwitchReason.SessionLock)
                {
                    sessionLocked = true;
                    if (notificationWindow != null && notificationWindow.IsVisible)
                    {
                        pendingNotificationWindow = true;
                        pendingNotificationOnDemand = showingActiveRemindersOnDemand;
                        notificationWindow.Hide();
                    }
                    if (pendingNotificationWindow && desktopAvailabilityTimer != null) desktopAvailabilityTimer.Start();
                }
                else if (e.Reason == SessionSwitchReason.SessionUnlock)
                {
                    sessionLocked = false;
                    TryShowPendingNotification();
                }
            }));
        }

        private void SaveReminders()
        {
            try
            {
                reminderStore.Save(reminders);
            }
            catch (Exception ex)
            {
                ConfirmationWindow.ShowMessage(MainWindow, "RemindDesk", "The reminders could not be saved.\n\n" + ex.Message);
            }
        }

        private static void CopyReminder(Reminder source, Reminder target)
        {
            bool timingChanged = source.Occurrence != target.Occurrence || source.NotifyAtEventOnly != target.NotifyAtEventOnly;
            target.Title = source.Title;
            target.Body = source.Body;
            target.Occurrence = source.Occurrence;
            target.AnchorMonth = source.AnchorMonth;
            target.AnchorDay = source.AnchorDay;
            target.Repeat = source.Repeat;
            target.NotifyAtEventOnly = source.NotifyAtEventOnly;
            if (timingChanged)
            {
                target.LastAlertStage = -1;
                target.SnoozeUntil = null;
            }
            else
            {
                target.LastAlertStage = source.LastAlertStage;
                target.SnoozeUntil = source.SnoozeUntil;
            }
            EnsureAnchor(target);
        }

        private static void EnsureAnchor(Reminder reminder)
        {
            if (reminder.AnchorMonth <= 0) reminder.AnchorMonth = reminder.Occurrence.Month;
            if (reminder.AnchorDay <= 0) reminder.AnchorDay = reminder.Occurrence.Day;
        }

        private void StartShowEventListener()
        {
            showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
            showEventThread = new Thread(new ThreadStart(delegate
            {
                while (!exiting)
                {
                    showEvent.WaitOne();
                    if (!exiting) Dispatcher.BeginInvoke(new Action(ShowMainWindow));
                }
            }));
            showEventThread.IsBackground = true;
            showEventThread.Start();
        }

        private static void SignalExistingInstance()
        {
            try
            {
                using (EventWaitHandle existing = EventWaitHandle.OpenExisting(ShowEventName)) existing.Set();
            }
            catch
            {
            }
        }
    }
}
