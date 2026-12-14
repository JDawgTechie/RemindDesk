using System;
using System.IO;

namespace RemindDesk.Services
{
    public static class AppDataPaths
    {
        public static string Root
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RemindDesk"); }
        }

        public static string SettingsFile
        {
            get { return Path.Combine(Root, "settings.xml"); }
        }

        public static string RemindersFile
        {
            get { return Path.Combine(Root, "reminders.xml"); }
        }
    }
}
