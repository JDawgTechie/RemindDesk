using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using RemindDesk.Services;

namespace RemindDesk
{
    public partial class CalendarPickerWindow : Window
    {
        private const double WindowCornerRadius = 18;
        private DateTime displayMonth;
        private DateTime selectedDate;

        public DateTime SelectedDate { get; private set; }

        public CalendarPickerWindow(DateTime selected)
        {
            InitializeComponent();
            ThemeService.Attach(this);
            selectedDate = selected.Date;
            displayMonth = new DateTime(selected.Year, selected.Month, 1);
            PopulateTimeControls(selected);
            RenderCalendar();
        }

        private void PreviousYear_Click(object sender, RoutedEventArgs e)
        {
            displayMonth = displayMonth.AddYears(-1);
            RenderCalendar();
        }

        private void NextYear_Click(object sender, RoutedEventArgs e)
        {
            displayMonth = displayMonth.AddYears(1);
            RenderCalendar();
        }

        private void PreviousMonth_Click(object sender, RoutedEventArgs e)
        {
            displayMonth = displayMonth.AddMonths(-1);
            RenderCalendar();
        }

        private void NextMonth_Click(object sender, RoutedEventArgs e)
        {
            displayMonth = displayMonth.AddMonths(1);
            RenderCalendar();
        }

        private void Today_Click(object sender, RoutedEventArgs e)
        {
            selectedDate = DateTime.Today;
            displayMonth = new DateTime(selectedDate.Year, selectedDate.Month, 1);
            RenderCalendar();
        }

        private void Day_Click(object sender, RoutedEventArgs e)
        {
            Button button = sender as Button;
            if (button == null) return;
            int day = Convert.ToInt32(button.Tag, CultureInfo.InvariantCulture);
            selectedDate = new DateTime(displayMonth.Year, displayMonth.Month, day);
            RenderCalendar();
        }

        private void PickDateTime_Click(object sender, RoutedEventArgs e)
        {
            int hour = Convert.ToInt32(cboHour.SelectedItem, CultureInfo.InvariantCulture);
            int minute = Convert.ToInt32(cboMinute.SelectedItem, CultureInfo.InvariantCulture);
            ComboBoxItem periodItem = (ComboBoxItem)cboPeriod.SelectedItem;
            bool isPm = string.Equals(periodItem.Content.ToString(), "PM", StringComparison.Ordinal);
            if (hour == 12) hour = 0;
            if (isPm) hour += 12;
            SelectedDate = selectedDate.AddHours(hour).AddMinutes(minute);
            DialogResult = true;
        }

        private void PopulateTimeControls(DateTime selected)
        {
            for (int hour = 1; hour <= 12; hour++)
            {
                cboHour.Items.Add(hour.ToString(CultureInfo.CurrentCulture));
            }
            for (int minute = 0; minute < 60; minute++)
            {
                cboMinute.Items.Add(minute.ToString("00", CultureInfo.CurrentCulture));
            }

            int displayHour = selected.Hour % 12;
            if (displayHour == 0) displayHour = 12;
            cboHour.SelectedItem = displayHour.ToString(CultureInfo.CurrentCulture);
            cboMinute.SelectedItem = selected.Minute.ToString("00", CultureInfo.CurrentCulture);
            cboPeriod.SelectedIndex = selected.Hour >= 12 ? 1 : 0;
        }

        private void RenderCalendar()
        {
            lblYear.Text = displayMonth.Year.ToString(CultureInfo.CurrentCulture);
            lblMonth.Text = displayMonth.ToString("MMMM", CultureInfo.CurrentCulture);
            dayGrid.Children.Clear();
            int leading = (int)displayMonth.DayOfWeek;
            int days = DateTime.DaysInMonth(displayMonth.Year, displayMonth.Month);
            for (int index = 0; index < 42; index++)
            {
                int day = index - leading + 1;
                if (day < 1 || day > days)
                {
                    dayGrid.Children.Add(new Border());
                    continue;
                }
                Button button = new Button
                {
                    Content = day.ToString(CultureInfo.CurrentCulture),
                    Tag = day,
                    Margin = new Thickness(2),
                    Padding = new Thickness(4),
                    MinHeight = 38,
                    Style = (Style)FindResource(new DateTime(displayMonth.Year, displayMonth.Month, day) == selectedDate ? "ModernButton" : "QuietButton")
                };
                button.Click += Day_Click;
                dayGrid.Children.Add(button);
            }
        }

        private void CloseWindowClicked(object sender, RoutedEventArgs e) => SystemCommands.CloseWindow(this);

        private void WindowFrameSizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (WindowFrame.ActualWidth <= 0 || WindowFrame.ActualHeight <= 0) return;
            WindowFrame.Clip = new RectangleGeometry(
                new Rect(0, 0, WindowFrame.ActualWidth, WindowFrame.ActualHeight),
                WindowCornerRadius,
                WindowCornerRadius);
        }
    }
}
