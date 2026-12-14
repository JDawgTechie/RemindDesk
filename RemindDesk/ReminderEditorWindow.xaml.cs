using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using RemindDesk.Models;
using RemindDesk.Services;

namespace RemindDesk
{
    public partial class ReminderEditorWindow : Window
    {
        private const double WindowCornerRadius = 18;
        private readonly App app;
        private readonly Reminder original;
        private bool initialized;
        private bool sanitizingWhenText;
        private NaturalDateParseResult parsedDate;

        public Reminder Result { get; private set; }

        public ReminderEditorWindow(App app, Reminder reminder)
        {
            this.app = app;
            original = reminder;
            InitializeComponent();
            ThemeService.Attach(this);
            DateTime defaultDate = DateTime.Today.AddHours(app.Settings.DefaultHour).AddMinutes(app.Settings.DefaultMinute);
            if (defaultDate <= DateTime.Now) defaultDate = defaultDate.AddDays(1);
            if (reminder == null)
            {
                SelectRepeat(RepeatKind.None);
                txtWhen.Text = FormatDate(defaultDate);
            }
            else
            {
                Title = "Edit Reminder";
                lblHeading.Text = "Edit Reminder";
                txtTitle.Text = reminder.Title;
                txtBody.Text = reminder.Body;
                txtWhen.Text = FormatDate(reminder.Occurrence);
                SelectRepeat(reminder.Repeat);
                chkEventOnly.IsChecked = reminder.NotifyAtEventOnly;
            }
            initialized = true;
            ValidateEditor();
            Loaded += delegate { txtTitle.Focus(); txtTitle.SelectAll(); };
        }

        private void Editor_Changed(object sender, EventArgs e)
        {
            if (initialized) ValidateEditor();
        }

        private void When_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (!sanitizingWhenText)
            {
                int caretIndex = txtWhen.CaretIndex;
                string originalText = txtWhen.Text;
                string sanitizedText = originalText.Replace(",", " ").Replace(".", string.Empty);
                if (!string.Equals(originalText, sanitizedText, StringComparison.Ordinal))
                {
                    int removedBeforeCaret = originalText.Substring(0, Math.Min(caretIndex, originalText.Length)).Replace(".", string.Empty).Length;
                    sanitizingWhenText = true;
                    txtWhen.Text = sanitizedText;
                    txtWhen.CaretIndex = Math.Min(removedBeforeCaret, sanitizedText.Length);
                    sanitizingWhenText = false;
                }
            }

            if (initialized) ValidateEditor();
        }

        private void When_GotKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
        {
            txtWhen.SelectAll();
        }

        private void When_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (!txtWhen.IsKeyboardFocusWithin)
            {
                txtWhen.Focus();
                e.Handled = true;
            }
        }

        private void PickDate_Click(object sender, RoutedEventArgs e)
        {
            DateTime selected = parsedDate != null && parsedDate.Success ? parsedDate.Value : DateTime.Today.AddHours(app.Settings.DefaultHour).AddMinutes(app.Settings.DefaultMinute);
            CalendarPickerWindow picker = new CalendarPickerWindow(selected) { Owner = this };
            if (picker.ShowDialog() != true) return;
            txtWhen.Text = FormatDate(picker.SelectedDate);
            txtWhen.Focus();
            txtWhen.CaretIndex = txtWhen.Text.Length;
        }

        private void CloseWindowClicked(object sender, RoutedEventArgs e)
        {
            SystemCommands.CloseWindow(this);
        }

        private void WindowFrameSizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (WindowFrame.ActualWidth <= 0 || WindowFrame.ActualHeight <= 0) return;
            WindowFrame.Clip = new RectangleGeometry(
                new Rect(0, 0, WindowFrame.ActualWidth, WindowFrame.ActualHeight),
                WindowCornerRadius,
                WindowCornerRadius);
        }

        private void Save_Click(object sender, RoutedEventArgs e)
        {
            ValidateEditor();
            if (!btnSave.IsEnabled) return;
            Reminder result = original == null ? new Reminder() : original.Clone();
            result.Title = txtTitle.Text.Trim();
            result.Body = txtBody.Text.Trim();
            result.Occurrence = parsedDate.Value;
            result.AnchorMonth = parsedDate.Value.Month;
            result.AnchorDay = parsedDate.Value.Day;
            ComboBoxItem repeatItem = (ComboBoxItem)cboRepeat.SelectedItem;
            result.Repeat = (RepeatKind)Enum.Parse(typeof(RepeatKind), repeatItem.Tag.ToString());
            result.NotifyAtEventOnly = chkEventOnly.IsChecked == true;
            Result = result;
            DialogResult = true;
        }

        private void ValidateEditor()
        {
            TimeSpan defaultTime = new TimeSpan(app.Settings.DefaultHour, app.Settings.DefaultMinute, 0);
            parsedDate = NaturalDateParser.Parse(txtWhen.Text, DateTime.Now, defaultTime);
            if (parsedDate.Success && parsedDate.SuggestedRepeat.HasValue) SelectRepeat(parsedDate.SuggestedRepeat.Value);
            bool titleValid = !string.IsNullOrWhiteSpace(txtTitle.Text);
            bool repeatValid = cboRepeat.SelectedItem != null;
            lblInterpretation.Text = parsedDate.Message;
            lblInterpretation.Foreground = (System.Windows.Media.Brush)FindResource(parsedDate.Success ? "SuccessBrush" : "DangerTextBrush");
            btnSave.IsEnabled = titleValid && parsedDate.Success && repeatValid;
            lblError.Text = titleValid ? string.Empty : "Enter a title";
        }

        private static string FormatDate(DateTime value)
        {
            return value.ToString("MMMM d yyyy 'at' h:mm tt");
        }

        private void SelectRepeat(RepeatKind repeat)
        {
            foreach (ComboBoxItem item in cboRepeat.Items)
            {
                if (string.Equals(item.Tag.ToString(), repeat.ToString(), StringComparison.OrdinalIgnoreCase))
                {
                    if (cboRepeat.SelectedItem != item) cboRepeat.SelectedItem = item;
                    return;
                }
            }
            cboRepeat.SelectedIndex = 0;
        }
    }
}
