using System.IO;
using System.Text;
using System.Xml;
using System.Xml.Serialization;
using RemindDesk.Models;

namespace RemindDesk.Services
{
    public sealed class SettingsService
    {
        private readonly XmlSerializer serializer = new XmlSerializer(typeof(AppSettings));

        public AppSettings Load()
        {
            if (!File.Exists(AppDataPaths.SettingsFile)) return new AppSettings();
            try
            {
                using (FileStream stream = File.OpenRead(AppDataPaths.SettingsFile))
                {
                    AppSettings settings = serializer.Deserialize(stream) as AppSettings;
                    return settings ?? new AppSettings();
                }
            }
            catch
            {
                return new AppSettings();
            }
        }

        public void Save(AppSettings settings)
        {
            try
            {
                Directory.CreateDirectory(AppDataPaths.Root);
                string temporaryPath = AppDataPaths.SettingsFile + ".tmp";
                XmlWriterSettings writerSettings = new XmlWriterSettings
                {
                    Encoding = new UTF8Encoding(false),
                    Indent = true
                };
                using (XmlWriter writer = XmlWriter.Create(temporaryPath, writerSettings)) serializer.Serialize(writer, settings);
                ReplaceFile(temporaryPath, AppDataPaths.SettingsFile);
            }
            catch
            {
            }
        }

        private static void ReplaceFile(string temporaryPath, string finalPath)
        {
            if (File.Exists(finalPath)) File.Replace(temporaryPath, finalPath, null);
            else File.Move(temporaryPath, finalPath);
        }
    }
}
