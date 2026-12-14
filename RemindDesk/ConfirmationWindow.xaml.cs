using System.Windows;
using System.Windows.Media;
using RemindDesk.Services;

namespace RemindDesk
{
    public partial class ConfirmationWindow : Window
    {
        private const double WindowCornerRadius = 18;

        public ConfirmationWindow(string title, string message, string affirmativeText)
        {
            InitializeComponent();
            ThemeService.Attach(this);
            lblTitle.Text = title;
            lblMessage.Text = message;
            btnYes.Content = affirmativeText;
            SizeChanged += WindowFrame_SizeChanged;
        }

        public static void ShowMessage(Window owner, string title, string message)
        {
            ConfirmationWindow dialog = new ConfirmationWindow(title, message, string.Empty);
            if (owner != null) dialog.Owner = owner;
            dialog.ConfirmationButtons.Visibility = Visibility.Collapsed;
            dialog.OkButton.Visibility = Visibility.Visible;
            dialog.ShowDialog();
        }

        private void Yes_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = true;
        }

        private void WindowFrame_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (WindowFrame.ActualWidth <= 0 || WindowFrame.ActualHeight <= 0) return;
            WindowFrame.Clip = new RectangleGeometry(
                new Rect(0, 0, WindowFrame.ActualWidth, WindowFrame.ActualHeight),
                WindowCornerRadius,
                WindowCornerRadius);
        }
    }
}
