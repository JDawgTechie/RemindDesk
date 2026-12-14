using System.Runtime.InteropServices;

namespace RemindDesk.Services
{
    public static class DesktopAvailabilityService
    {
        private const uint GetScreenSaverRunning = 0x0072;

        public static bool IsScreenSaverRunning()
        {
            bool running;
            return SystemParametersInfo(GetScreenSaverRunning, 0, out running, 0) && running;
        }

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SystemParametersInfo(uint action, uint parameter, [MarshalAs(UnmanagedType.Bool)] out bool value, uint update);
    }
}
