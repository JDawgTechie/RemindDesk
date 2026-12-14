using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using RemindDesk.Models;
using RemindDesk.Services;

namespace RemindDesk
{
    public partial class NotificationWindow : Window
    {
        private const double WindowCornerRadius = 18;
        private readonly App app;
        private bool allowClose;

        public NotificationWindow(App app)
        {
            this.app = app;
            InitializeComponent();
            WindowChromeService.Attach(this, WindowFrame);
            ThemeService.Attach(this);
            WindowPlacementService.Restore(this, app.Settings.NotificationWindow);
            SelectSnooze(app.Settings.DefaultSnoozeMinutes);
            SizeChanged += WindowFrame_SizeChanged;
            StateChanged += WindowFrame_StateChanged;
        }

        public void AllowClose()
        {
            allowClose = true;
        }

        public void SetReminders(IReadOnlyList<Reminder> reminders)
        {
            string selectedId = (lstActive.SelectedItem as Reminder)?.Id;
            List<Reminder> ordered = reminders.OrderBy(item => item.Occurrence).ThenBy(item => item.Title, StringComparer.CurrentCultureIgnoreCase).ToList();
            lstActive.ItemsSource = ordered;
            lblActiveCount.Text = ordered.Count == 1 ? "1 reminder needs your attention" : ordered.Count + " reminders need your attention";
            bool multiple = ordered.Count > 1;
            colList.Width = multiple ? new GridLength(310) : new GridLength(0);
            colGap.Width = multiple ? new GridLength(14) : new GridLength(0);
            pnlList.Visibility = multiple ? Visibility.Visible : Visibility.Collapsed;
            Reminder selected = ordered.FirstOrDefault(item => string.Equals(item.Id, selectedId, StringComparison.OrdinalIgnoreCase)) ?? ordered.FirstOrDefault();
            lstActive.SelectedItem = selected;
            ShowDetails(selected);
        }

        public void ShowInFront()
        {
            if (!IsVisible) ThemeService.ShowWhenReady(this, Show);
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            Topmost = false;
            Topmost = true;
            Activate();
            Focus();
        }

        public void RefreshRendering()
        {
            InvalidateMeasure();
            InvalidateArrange();
            InvalidateVisual();
            UpdateLayout();
            Dispatcher.BeginInvoke(new Action(delegate
            {
                InvalidateVisual();
                UpdateLayout();
            }), DispatcherPriority.Render);
        }

        private void Window_Closing(object sender, CancelEventArgs e)
        {
            WindowPlacementService.Save(this, app.Settings.NotificationWindow);
            app.SaveSettings();
            if (allowClose) return;
            e.Cancel = true;
            Hide();
        }

        private void Active_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            ShowDetails(lstActive.SelectedItem as Reminder);
        }

        private void Snooze_Click(object sender, RoutedEventArgs e)
        {
            Reminder reminder = CurrentReminder();
            ComboBoxItem option = cboSnooze.SelectedItem as ComboBoxItem;
            if (reminder == null || option == null) return;
            app.SnoozeReminder(reminder, Convert.ToInt32(option.Tag));
        }

        private void Dismiss_Click(object sender, RoutedEventArgs e)
        {
            Reminder reminder = CurrentReminder();
            if (reminder == null) return;
            app.DismissReminder(reminder);
        }

        private void OpenApp_Click(object sender, RoutedEventArgs e)
        {
            app.ShowMainWindow();
        }

        private void MinimizeWindowClicked(object sender, RoutedEventArgs e) => SystemCommands.MinimizeWindow(this);

        private void MaximizeWindowClicked(object sender, RoutedEventArgs e)
        {
            if (WindowState == WindowState.Maximized) SystemCommands.RestoreWindow(this);
            else SystemCommands.MaximizeWindow(this);
        }

        private void CloseWindowClicked(object sender, RoutedEventArgs e) => SystemCommands.CloseWindow(this);

        private Reminder CurrentReminder()
        {
            return lstActive.SelectedItem as Reminder ?? app.ActiveReminders.FirstOrDefault();
        }

        private void ShowDetails(Reminder reminder)
        {
            if (reminder == null)
            {
                lblTitle.Text = string.Empty;
                lblState.Text = string.Empty;
                lblWhen.Text = string.Empty;
                lblBody.Text = string.Empty;
                return;
            }
            lblTitle.Text = reminder.Title;
            lblState.Text = reminder.StateDisplay;
            lblWhen.Text = reminder.OccurrenceDisplay;
            lblBody.Text = string.IsNullOrWhiteSpace(reminder.Body) ? "No additional information" : reminder.Body;
            lblBody.Foreground = string.IsNullOrWhiteSpace(reminder.Body) ? (System.Windows.Media.Brush)FindResource("MutedBrush") : (System.Windows.Media.Brush)FindResource("InkBrush");
        }

        private void SelectSnooze(int minutes)
        {
            foreach (ComboBoxItem item in cboSnooze.Items)
            {
                if (Convert.ToInt32(item.Tag) == minutes)
                {
                    cboSnooze.SelectedItem = item;
                    return;
                }
            }
            cboSnooze.SelectedIndex = 1;
        }

        private void WindowFrame_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            UpdateWindowFrameClip();
        }

        private void WindowFrame_StateChanged(object sender, EventArgs e)
        {
            UpdateWindowFrameClip();
        }

        private void UpdateWindowFrameClip()
        {
            if (WindowFrame.ActualWidth <= 0 || WindowFrame.ActualHeight <= 0) return;
            double radius = WindowState == WindowState.Maximized ? 0 : WindowCornerRadius;
            WindowFrame.CornerRadius = new CornerRadius(radius);
            WindowFrame.Clip = new RectangleGeometry(
                new Rect(0, 0, WindowFrame.ActualWidth, WindowFrame.ActualHeight),
                radius,
                radius);
        }
    }
}
