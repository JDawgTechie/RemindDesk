using System;

namespace RemindDesk.Models
{
    public enum ThemeMode
    {
        Dark,
        Light
    }

    [Serializable]
    public sealed class WindowPlacement
    {
        public double Left { get; set; } = -1;
        public double Top { get; set; } = -1;
        public double Width { get; set; }
        public double Height { get; set; }
        public bool IsMaximized { get; set; }
    }

    [Serializable]
    public sealed class AppSettings
    {
        public ThemeMode Theme { get; set; } = ThemeMode.Dark;
        public bool StartWithWindows { get; set; } = true;
        public bool ShowReminderWindowAutomatically { get; set; } = true;
        public int DefaultHour { get; set; } = 9;
        public int DefaultMinute { get; set; }
        public int DefaultSnoozeMinutes { get; set; } = 30;
        public double ReminderPaneRatio { get; set; }
        public WindowPlacement MainWindow { get; set; } = new WindowPlacement { Width = 1180, Height = 740 };
        public WindowPlacement NotificationWindow { get; set; } = new WindowPlacement { Width = 920, Height = 580 };
    }
}
