using System;
using System.Windows;
using RemindDesk.Models;

namespace RemindDesk.Services
{
    public static class WindowPlacementService
    {
        public static void Restore(Window window, WindowPlacement placement)
        {
            if (placement == null) return;
            window.Width = Math.Max(window.MinWidth, placement.Width > 0 ? placement.Width : window.Width);
            window.Height = Math.Max(window.MinHeight, placement.Height > 0 ? placement.Height : window.Height);
            if (IsVisible(placement))
            {
                window.WindowStartupLocation = WindowStartupLocation.Manual;
                window.Left = placement.Left;
                window.Top = placement.Top;
            }
            else
            {
                window.WindowStartupLocation = WindowStartupLocation.CenterScreen;
            }
            if (placement.IsMaximized) window.WindowState = WindowState.Maximized;
        }

        public static void Save(Window window, WindowPlacement placement)
        {
            if (window == null || placement == null) return;
            Rect bounds = window.WindowState == WindowState.Normal ? new Rect(window.Left, window.Top, window.Width, window.Height) : window.RestoreBounds;
            if (bounds.Width <= 0 || bounds.Height <= 0) return;
            placement.Left = bounds.Left;
            placement.Top = bounds.Top;
            placement.Width = bounds.Width;
            placement.Height = bounds.Height;
            placement.IsMaximized = window.WindowState == WindowState.Maximized;
        }

        private static bool IsVisible(WindowPlacement placement)
        {
            if (placement.Left < SystemParameters.VirtualScreenLeft - placement.Width || placement.Top < SystemParameters.VirtualScreenTop - placement.Height) return false;
            Rect saved = new Rect(placement.Left, placement.Top, Math.Max(100, placement.Width), Math.Max(100, placement.Height));
            Rect desktop = new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop, SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);
            Rect intersection = Rect.Intersect(saved, desktop);
            return !intersection.IsEmpty && intersection.Width >= 80 && intersection.Height >= 80;
        }
    }
}
