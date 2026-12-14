using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using RemindDesk.Models;

namespace RemindDesk.Services
{
    public static class ThemeService
    {
        private const int DarkModeOld = 19;
        private const int DarkMode = 20;
        private const int Cloak = 13;
        private const int BorderColor = 34;
        private const int CaptionColor = 35;
        private const int TextColor = 36;
        private static ThemeMode current = ThemeMode.Dark;

        public static ThemeMode Current
        {
            get { return current; }
        }

        public static void Apply(ThemeMode mode)
        {
            current = mode;
            bool dark = mode == ThemeMode.Dark;
            SetBrush("InkBrush", dark ? "#EDF0F3" : "#1F2937");
            SetBrush("MutedBrush", dark ? "#A7AFB9" : "#6B7280");
            SetBrush("SurfaceBrush", dark ? "#191C20" : "#F8FAFC");
            SetBrush("PanelBrush", dark ? "#22262C" : "#FFFFFF");
            SetBrush("LineBrush", dark ? "#383E46" : "#D9E1EC");
            SetBrush("TextControlBrush", dark ? "#22262C" : "#FFFFFF");
            SetBrush("QuietButtonBrush", dark ? "#2A2F36" : "#EEF2F7");
            SetBrush("QuietButtonHoverBrush", dark ? "#323840" : "#E2E8F0");
            SetBrush("QuietButtonBorderBrush", dark ? "#383E46" : "#D6DEE9");
            SetBrush("QuietButtonHoverBorderBrush", dark ? "#4A515B" : "#C8D3E1");
            SetBrush("RowHoverBrush", dark ? "#303A46" : "#EAF2FF");
            SetBrush("RowHoverBorderBrush", dark ? "#4D6F9D" : "#BFD7FF");
            SetBrush("RowSelectedBrush", dark ? "#29384A" : "#E2EAF4");
            SetBrush("DangerTextBrush", dark ? "#F08B94" : "#B91C1C");
            SetBrush("SuccessBrush", dark ? "#7FB59D" : "#3F7A64");
            SetBrush("SnoozedBrush", dark ? "#B9A56B" : "#8B6D20");
            foreach (Window window in Application.Current.Windows) ApplyWindow(window, false);
        }

        public static void Attach(Window window)
        {
            double intendedOpacity = window.Opacity;
            bool revealed = false;
            window.Opacity = 0;
            window.SourceInitialized += delegate { ApplyWindow(window, true); };
            window.ContentRendered += delegate
            {
                if (revealed) return;
                revealed = true;
                window.Dispatcher.BeginInvoke(new Action(delegate
                {
                    Reveal(window);
                    window.Opacity = intendedOpacity;
                }), DispatcherPriority.Render);
            };
        }

        public static void ShowWhenReady(Window window, Action showWindow)
        {
            window.Opacity = 0;
            ApplyWindow(window, true);
            showWindow();
            ApplyWindow(window, true);
            window.InvalidateMeasure();
            window.InvalidateArrange();
            window.InvalidateVisual();
            window.UpdateLayout();
            window.Dispatcher.BeginInvoke(new Action(delegate
            {
                window.Dispatcher.BeginInvoke(new Action(delegate
                {
                    Reveal(window);
                    window.Opacity = 1;
                }), DispatcherPriority.ContextIdle);
            }), DispatcherPriority.Render);
        }

        private static void ApplyWindow(Window window, bool cloak)
        {
            IntPtr handle = new WindowInteropHelper(window).Handle;
            if (handle == IntPtr.Zero) return;
            bool dark = current == ThemeMode.Dark;
            HwndSource source = HwndSource.FromHwnd(handle);
            if (source != null && source.CompositionTarget != null)
            {
                source.CompositionTarget.BackgroundColor = window.AllowsTransparency
                    ? Colors.Transparent
                    : (Color)ColorConverter.ConvertFromString(dark ? "#191C20" : "#F8FAFC");
            }
            int darkValue = dark ? 1 : 0;
            if (DwmSetWindowAttribute(handle, DarkMode, ref darkValue, sizeof(int)) != 0) DwmSetWindowAttribute(handle, DarkModeOld, ref darkValue, sizeof(int));
            int caption = ColorRef(dark ? Color.FromRgb(0x19, 0x1C, 0x20) : Colors.White);
            int text = ColorRef(dark ? Color.FromRgb(0xED, 0xF0, 0xF3) : Colors.Black);
            int border = ColorRef(dark ? Color.FromRgb(0x38, 0x3E, 0x46) : Color.FromRgb(0xD9, 0xE1, 0xEC));
            DwmSetWindowAttribute(handle, CaptionColor, ref caption, sizeof(int));
            DwmSetWindowAttribute(handle, TextColor, ref text, sizeof(int));
            DwmSetWindowAttribute(handle, BorderColor, ref border, sizeof(int));
            RefreshTitleBar(handle);
            if (cloak)
            {
                int value = 1;
                DwmSetWindowAttribute(handle, Cloak, ref value, sizeof(int));
            }
        }

        private static void Reveal(Window window)
        {
            IntPtr handle = new WindowInteropHelper(window).Handle;
            if (handle == IntPtr.Zero) return;
            DwmFlush();
            int value = 0;
            DwmSetWindowAttribute(handle, Cloak, ref value, sizeof(int));
        }

        private static void SetBrush(string key, string value)
        {
            Application.Current.Resources[key] = new SolidColorBrush((Color)ColorConverter.ConvertFromString(value));
        }

        private static int ColorRef(Color color)
        {
            return color.R | color.G << 8 | color.B << 16;
        }

        private static void RefreshTitleBar(IntPtr handle)
        {
            SetWindowPos(handle, IntPtr.Zero, 0, 0, 0, 0, 0x0037);
            if (GetForegroundWindow() == handle)
            {
                SendMessage(handle, 0x0086, IntPtr.Zero, IntPtr.Zero);
                SendMessage(handle, 0x0086, new IntPtr(1), IntPtr.Zero);
            }
            RedrawWindow(handle, IntPtr.Zero, IntPtr.Zero, 0x0501);
            DwmFlush();
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        [DllImport("dwmapi.dll")]
        private static extern int DwmFlush();

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetWindowPos(IntPtr hwnd, IntPtr insertAfter, int x, int y, int width, int height, uint flags);

        [DllImport("user32.dll")]
        private static extern bool RedrawWindow(IntPtr hwnd, IntPtr updateRectangle, IntPtr updateRegion, uint flags);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam);
    }
}
