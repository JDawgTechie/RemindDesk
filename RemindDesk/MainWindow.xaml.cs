using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;
using RemindDesk.Models;
using RemindDesk.Services;

namespace RemindDesk
{
    public partial class MainWindow : Window
    {
        private const double WindowCornerRadius = 18;
        private const int RestoreWindow = 9;
        private const double MaximumReminderPaneRatio = 0.64;
        private const double MinimumReminderPaneWidth = 280;
        private const double MinimumDetailsPaneWidth = 300;
        private const double ReminderScrollDurationMilliseconds = 250;
        private readonly App app;
        private readonly Stopwatch reminderScrollStopwatch = new Stopwatch();
        private ScrollViewer reminderScrollViewer;
        private double reminderScrollStart;
        private double reminderScrollTarget;
        private bool reminderScrollAnimating;
        private bool allowClose;
        private bool loadingSettings;
        private bool movingToTray;
        private WindowState lastVisibleState = WindowState.Normal;

        public MainWindow(App app)
        {
            this.app = app;
            InitializeComponent();
            SmoothScrolling.SmoothScrollService.SetIsEnabled(lstReminders, false);
            WindowChromeService.Attach(this, WindowFrame);
            ThemeService.Attach(this);
            WindowPlacementService.Restore(this, app.Settings.MainWindow);
            lastVisibleState = WindowState;
            PopulateTimeControls();
            RefreshSettings();
            RefreshReminders();
        }

        public void AllowClose()
        {
            allowClose = true;
        }

        public void RestoreFromTray()
        {
            bool returningFromTray = !IsVisible || WindowState == WindowState.Minimized;
            WindowState targetState = lastVisibleState == WindowState.Minimized ? WindowState.Normal : lastVisibleState;
            movingToTray = true;
            try
            {
                ThemeService.ShowWhenReady(this, delegate
                {
                    if (WindowState == WindowState.Minimized) WindowState = targetState;
                    if (!IsVisible) Show();
                    IntPtr handle = new WindowInteropHelper(this).Handle;
                    if (handle != IntPtr.Zero) ShowWindow(handle, RestoreWindow);
                    WindowState = targetState == WindowState.Maximized ? WindowState.Maximized : WindowState.Normal;
                    if (returningFromTray) RefreshReminders(true);
                });
            }
            finally
            {
                movingToTray = false;
            }
            Activate();
            Focus();
        }

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr handle, int command);

        public void RefreshReminders(bool selectNext = false)
        {
            if (!IsInitialized) return;
            string selectedId = selectNext ? null : (lstReminders.SelectedItem as Reminder)?.Id;
            List<Reminder> ordered = app.Reminders.OrderByDescending(item => item.IsActive).ThenBy(item => item.Occurrence).ThenBy(item => item.Title, StringComparer.CurrentCultureIgnoreCase).ToList();
            lstReminders.ItemsSource = ordered;
            lblReminderCount.Text = ordered.Count == 1 ? "1 reminder" : ordered.Count + " reminders";
            pnlEmptyList.Visibility = ordered.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            Reminder selected = selectNext
                ? ordered.FirstOrDefault()
                : ordered.FirstOrDefault(item => string.Equals(item.Id, selectedId, StringComparison.OrdinalIgnoreCase)) ?? ordered.FirstOrDefault();
            if (selected != null)
            {
                lstReminders.SelectedItem = selected;
                if (selectNext) lstReminders.ScrollIntoView(selected);
                ShowDetails(selected);
            }
            else ShowDetails(null);
        }

        public void SelectReminder(Reminder reminder)
        {
            RefreshReminders();
            lstReminders.SelectedItem = reminder;
            lstReminders.ScrollIntoView(reminder);
        }

        public void RefreshSettings()
        {
            if (!IsInitialized) return;
            loadingSettings = true;
            bool dark = app.Settings.Theme == ThemeMode.Dark;
            tglTheme.IsChecked = dark;
            lblThemeState.Text = dark ? "Dark" : "Light";
            tglStartWithWindows.IsChecked = app.Settings.StartWithWindows;
            lblStartWithWindowsState.Text = app.Settings.StartWithWindows ? "On" : "Off";
            tglAutomaticPopup.IsChecked = app.Settings.ShowReminderWindowAutomatically;
            lblAutomaticPopupState.Text = app.Settings.ShowReminderWindowAutomatically ? "On" : "Off";
            int displayHour = app.Settings.DefaultHour % 12;
            if (displayHour == 0) displayHour = 12;
            cboDefaultHour.SelectedItem = displayHour;
            cboDefaultMinute.SelectedItem = app.Settings.DefaultMinute.ToString("00");
            cboDefaultAmPm.SelectedItem = app.Settings.DefaultHour >= 12 ? "PM" : "AM";
            SelectSnooze(app.Settings.DefaultSnoozeMinutes);
            loadingSettings = false;
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            RefreshReminders();
            RestoreMainSplitter();
        }

        private void MainSplitter_DragDelta(object sender, DragDeltaEventArgs e)
        {
            double usableWidth = GetUsableMainPaneWidth();
            if (usableWidth <= 0) return;

            double maximumWidth = Math.Min(usableWidth * MaximumReminderPaneRatio, usableWidth - MinimumDetailsPaneWidth);
            double reminderWidth = Math.Max(
                MinimumReminderPaneWidth,
                Math.Min(reminderPaneColumn.ActualWidth + e.HorizontalChange, maximumWidth));
            double detailsWidth = usableWidth - reminderWidth;

            reminderPaneColumn.Width = new GridLength(reminderWidth, GridUnitType.Star);
            detailsPaneColumn.Width = new GridLength(detailsWidth, GridUnitType.Star);
            app.Settings.ReminderPaneRatio = reminderWidth / usableWidth;
        }

        private void MainSplitter_DragCompleted(object sender, DragCompletedEventArgs e)
        {
            app.SaveSettings();
        }

        private void RestoreMainSplitter()
        {
            double usableWidth = GetUsableMainPaneWidth();
            double savedRatio = app.Settings.ReminderPaneRatio;
            if (usableWidth <= 0 || savedRatio <= 0) return;

            double maximumWidth = Math.Min(usableWidth * MaximumReminderPaneRatio, usableWidth - MinimumDetailsPaneWidth);
            double reminderWidth = Math.Max(MinimumReminderPaneWidth, Math.Min(usableWidth * savedRatio, maximumWidth));
            double detailsWidth = usableWidth - reminderWidth;
            reminderPaneColumn.Width = new GridLength(reminderWidth, GridUnitType.Star);
            detailsPaneColumn.Width = new GridLength(detailsWidth, GridUnitType.Star);
            app.Settings.ReminderPaneRatio = reminderWidth / usableWidth;
        }

        private double GetUsableMainPaneWidth()
        {
            return Math.Max(0, pnlMain.ActualWidth - mainSplitter.ActualWidth);
        }

        private void Window_Closing(object sender, CancelEventArgs e)
        {
            WindowPlacementService.Save(this, app.Settings.MainWindow);
            app.SaveSettings();
            if (allowClose) return;
            e.Cancel = true;
            Hide();
        }

        private void Window_StateChanged(object sender, EventArgs e)
        {
            UpdateWindowFrameClip();
            if (movingToTray) return;
            if (WindowState != WindowState.Minimized)
            {
                lastVisibleState = WindowState;
                return;
            }
            WindowPlacementService.Save(this, app.Settings.MainWindow);
            app.Settings.MainWindow.IsMaximized = lastVisibleState == WindowState.Maximized;
            app.SaveSettings();
            movingToTray = true;
            try
            {
                Hide();
                WindowState = lastVisibleState == WindowState.Minimized ? WindowState.Normal : lastVisibleState;
            }
            finally
            {
                movingToTray = false;
            }
        }

        private void Settings_Click(object sender, RoutedEventArgs e)
        {
            bool showSettings = pnlSettings.Visibility != Visibility.Visible;
            btnNewReminder.Visibility = showSettings ? Visibility.Hidden : Visibility.Visible;
            pnlMain.Visibility = showSettings ? Visibility.Collapsed : Visibility.Visible;
            pnlSettings.Visibility = showSettings ? Visibility.Visible : Visibility.Collapsed;
            SettingsGlyph.Text = showSettings ? "\uE72B" : "\uE713";
            SettingsButton.ToolTip = showSettings ? "Return" : "Settings";
            if (showSettings) RefreshSettings();
        }

        private void MinimizeWindowClicked(object sender, RoutedEventArgs e) => SystemCommands.MinimizeWindow(this);

        private void MaximizeWindowClicked(object sender, RoutedEventArgs e)
        {
            if (WindowState == WindowState.Maximized) SystemCommands.RestoreWindow(this);
            else SystemCommands.MaximizeWindow(this);
        }

        private void CloseWindowClicked(object sender, RoutedEventArgs e) => SystemCommands.CloseWindow(this);

        private void WindowFrameSizeChanged(object sender, SizeChangedEventArgs e) => UpdateWindowFrameClip();

        private void UpdateWindowFrameClip()
        {
            if (WindowFrame.ActualWidth <= 0 || WindowFrame.ActualHeight <= 0) return;
            double radius = WindowState == WindowState.Maximized ? 0 : WindowCornerRadius;
            WindowFrame.CornerRadius = new CornerRadius(radius);
            WindowFrame.Clip = new RectangleGeometry(new Rect(0, 0, WindowFrame.ActualWidth, WindowFrame.ActualHeight), radius, radius);
        }

        private void NewReminder_Click(object sender, RoutedEventArgs e)
        {
            app.ShowNewReminder();
        }

        private void Reminder_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            ShowDetails(lstReminders.SelectedItem as Reminder);
        }

        private void ReminderList_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            ScrollViewer viewer = FindVisualChild<ScrollViewer>(lstReminders);
            if (viewer == null) return;

            if (!ReferenceEquals(reminderScrollViewer, viewer))
            {
                StopReminderScrollAnimation();
                reminderScrollViewer = viewer;
            }

            if (!reminderScrollAnimating) reminderScrollTarget = viewer.VerticalOffset;
            double itemHeight = GetReminderScrollStep();
            double wheelNotches = e.Delta / 120d;
            reminderScrollTarget = Math.Max(0, Math.Min(viewer.ScrollableHeight, reminderScrollTarget - wheelNotches * itemHeight));

            reminderScrollStart = viewer.VerticalOffset;
            reminderScrollStopwatch.Restart();
            if (!reminderScrollAnimating)
            {
                CompositionTarget.Rendering += ReminderScrollFrame;
                reminderScrollAnimating = true;
            }
            e.Handled = true;
        }

        private double GetReminderScrollStep()
        {
            ListBoxItem item = FindVisualChild<ListBoxItem>(lstReminders);
            if (item == null || item.ActualHeight <= 0) return 96;
            return item.ActualHeight + item.Margin.Top + item.Margin.Bottom;
        }

        private void ReminderScrollFrame(object sender, EventArgs e)
        {
            if (reminderScrollViewer == null)
            {
                StopReminderScrollAnimation();
                return;
            }

            reminderScrollTarget = Math.Max(0, Math.Min(reminderScrollViewer.ScrollableHeight, reminderScrollTarget));
            double progress = Math.Min(1, reminderScrollStopwatch.Elapsed.TotalMilliseconds / ReminderScrollDurationMilliseconds);
            double easedProgress = 1 - Math.Pow(1 - progress, 3);
            double offset = reminderScrollStart + ((reminderScrollTarget - reminderScrollStart) * easedProgress);
            reminderScrollViewer.ScrollToVerticalOffset(offset);

            if (progress >= 1)
            {
                reminderScrollViewer.ScrollToVerticalOffset(reminderScrollTarget);
                StopReminderScrollAnimation();
            }
        }

        private void StopReminderScrollAnimation()
        {
            if (reminderScrollAnimating)
            {
                CompositionTarget.Rendering -= ReminderScrollFrame;
                reminderScrollAnimating = false;
            }
            reminderScrollStopwatch.Stop();
        }

        private static T FindVisualChild<T>(DependencyObject parent) where T : DependencyObject
        {
            if (parent == null) return null;
            int childCount = VisualTreeHelper.GetChildrenCount(parent);
            for (int index = 0; index < childCount; index++)
            {
                DependencyObject child = VisualTreeHelper.GetChild(parent, index);
                T match = child as T;
                if (match != null) return match;
                match = FindVisualChild<T>(child);
                if (match != null) return match;
            }
            return null;
        }

        private void Reminder_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            Reminder reminder = lstReminders.SelectedItem as Reminder;
            if (reminder != null) app.EditReminder(reminder);
        }

        private void EditReminder_Click(object sender, RoutedEventArgs e)
        {
            Reminder reminder = lstReminders.SelectedItem as Reminder;
            if (reminder != null) app.EditReminder(reminder);
        }

        private void DeleteReminder_Click(object sender, RoutedEventArgs e)
        {
            Reminder reminder = lstReminders.SelectedItem as Reminder;
            if (reminder == null) return;
            ConfirmationWindow confirmation = new ConfirmationWindow("Delete reminder?", "Delete \"" + reminder.Title + "\"? This cannot be undone.", "Delete") { Owner = this };
            if (confirmation.ShowDialog() == true) app.DeleteReminder(reminder);
        }

        private void ShowDetails(Reminder reminder)
        {
            bool hasReminder = reminder != null;
            pnlDetails.Visibility = hasReminder ? Visibility.Visible : Visibility.Collapsed;
            pnlEmptyDetails.Visibility = hasReminder ? Visibility.Collapsed : Visibility.Visible;
            if (!hasReminder) return;
            lblDetailTitle.Text = reminder.Title;
            lblDetailState.Text = reminder.StateDisplay;
            lblDetailWhen.Text = reminder.OccurrenceDisplay;
            lblDetailRepeat.Text = reminder.RepeatDisplay;
            lblDetailPlan.Text = reminder.AlertPlanDisplay;
            lblDetailBody.Text = string.IsNullOrWhiteSpace(reminder.Body) ? "No additional information" : reminder.Body;
            lblDetailBody.Foreground = string.IsNullOrWhiteSpace(reminder.Body) ? (System.Windows.Media.Brush)FindResource("MutedBrush") : (System.Windows.Media.Brush)FindResource("InkBrush");
        }

        private void Theme_Changed(object sender, RoutedEventArgs e)
        {
            if (loadingSettings) return;
            bool dark = tglTheme.IsChecked == true;
            lblThemeState.Text = dark ? "Dark" : "Light";
            app.SetTheme(dark ? ThemeMode.Dark : ThemeMode.Light);
        }

        private void StartWithWindows_Changed(object sender, RoutedEventArgs e)
        {
            if (loadingSettings) return;
            bool enabled = tglStartWithWindows.IsChecked == true;
            if (!app.SetStartWithWindows(enabled))
            {
                lblSettingsStatus.Text = "Windows startup could not be changed";
                RefreshSettings();
                return;
            }
            lblStartWithWindowsState.Text = enabled ? "On" : "Off";
            lblSettingsStatus.Text = enabled ? "RemindDesk will start with Windows" : "RemindDesk will not start with Windows";
        }

        private void AutomaticPopup_Changed(object sender, RoutedEventArgs e)
        {
            if (loadingSettings) return;
            bool enabled = tglAutomaticPopup.IsChecked == true;
            app.SetAutomaticPopup(enabled);
            lblAutomaticPopupState.Text = enabled ? "On" : "Off";
            lblSettingsStatus.Text = enabled ? "Reminder windows will appear automatically" : "Active reminders will wait in the tray";
        }

        private void Defaults_Changed(object sender, SelectionChangedEventArgs e)
        {
            if (loadingSettings || cboDefaultHour.SelectedItem == null || cboDefaultMinute.SelectedItem == null || cboDefaultAmPm.SelectedItem == null || cboDefaultSnooze.SelectedItem == null) return;
            int hour = Convert.ToInt32(cboDefaultHour.SelectedItem);
            int minute = Convert.ToInt32(cboDefaultMinute.SelectedItem);
            string amPm = cboDefaultAmPm.SelectedItem.ToString();
            if (hour == 12) hour = 0;
            if (string.Equals(amPm, "PM", StringComparison.OrdinalIgnoreCase)) hour += 12;
            ComboBoxItem snoozeItem = (ComboBoxItem)cboDefaultSnooze.SelectedItem;
            int snooze = Convert.ToInt32(snoozeItem.Tag);
            app.SaveDefaults(hour, minute, snooze);
            lblSettingsStatus.Text = "Reminder defaults updated";
        }

        private void Import_Click(object sender, RoutedEventArgs e)
        {
            OpenFileDialog dialog = new OpenFileDialog { Title = "Import Reminders", Filter = "RemindDesk reminders (*.xml)|*.xml|All files (*.*)|*.*" };
            if (dialog.ShowDialog(this) != true) return;
            try
            {
                int count = app.ImportReminders(dialog.FileName);
                lblSettingsStatus.Text = count == 1 ? "1 reminder imported" : count + " reminders imported";
            }
            catch (Exception ex)
            {
                ConfirmationWindow.ShowMessage(this, "RemindDesk", "The reminder file could not be imported.\n\n" + ex.Message);
            }
        }

        private void Export_Click(object sender, RoutedEventArgs e)
        {
            SaveFileDialog dialog = new SaveFileDialog { Title = "Export Reminders", Filter = "RemindDesk reminders (*.xml)|*.xml", FileName = "RemindDesk Reminders.xml", AddExtension = true };
            if (dialog.ShowDialog(this) != true) return;
            try
            {
                app.ExportReminders(dialog.FileName);
                lblSettingsStatus.Text = app.Reminders.Count == 1 ? "1 reminder exported" : app.Reminders.Count + " reminders exported";
            }
            catch (Exception ex)
            {
                ConfirmationWindow.ShowMessage(this, "RemindDesk", "The reminders could not be exported.\n\n" + ex.Message);
            }
        }

        private void PopulateTimeControls()
        {
            for (int hour = 1; hour <= 12; hour++) cboDefaultHour.Items.Add(hour);
            for (int minute = 0; minute < 60; minute += 5) cboDefaultMinute.Items.Add(minute.ToString("00"));
            cboDefaultAmPm.Items.Add("AM");
            cboDefaultAmPm.Items.Add("PM");
        }

        private void SelectSnooze(int minutes)
        {
            foreach (ComboBoxItem item in cboDefaultSnooze.Items)
            {
                if (Convert.ToInt32(item.Tag) == minutes)
                {
                    cboDefaultSnooze.SelectedItem = item;
                    return;
                }
            }
            cboDefaultSnooze.SelectedIndex = 1;
        }
    }
}
