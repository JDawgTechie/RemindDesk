using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml;
using System.Xml.Serialization;
using RemindDesk.Models;

namespace RemindDesk.Services
{
    public sealed class ReminderStore
    {
        private readonly XmlSerializer serializer = new XmlSerializer(typeof(ReminderCollection));

        public List<Reminder> Load()
        {
            return LoadFrom(AppDataPaths.RemindersFile);
        }

        public void Save(IEnumerable<Reminder> reminders)
        {
            Directory.CreateDirectory(AppDataPaths.Root);
            SaveTo(AppDataPaths.RemindersFile, reminders);
        }

        public void Export(string path, IEnumerable<Reminder> reminders)
        {
            SaveTo(path, reminders);
        }

        public List<Reminder> Import(string path)
        {
            return LoadFrom(path);
        }

        private List<Reminder> LoadFrom(string path)
        {
            if (!File.Exists(path)) return new List<Reminder>();
            using (FileStream stream = File.OpenRead(path))
            {
                ReminderCollection collection = serializer.Deserialize(stream) as ReminderCollection;
                if (collection == null || collection.Items == null) return new List<Reminder>();
                return collection.Items.Where(IsValid).ToList();
            }
        }

        private void SaveTo(string path, IEnumerable<Reminder> reminders)
        {
            string directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrWhiteSpace(directory)) Directory.CreateDirectory(directory);
            string temporaryPath = path + ".tmp";
            XmlWriterSettings settings = new XmlWriterSettings
            {
                Encoding = new UTF8Encoding(false),
                Indent = true
            };
            ReminderCollection collection = new ReminderCollection { Items = reminders.Select(item => item.Clone()).ToList() };
            using (XmlWriter writer = XmlWriter.Create(temporaryPath, settings)) serializer.Serialize(writer, collection);
            if (File.Exists(path)) File.Replace(temporaryPath, path, null);
            else File.Move(temporaryPath, path);
        }

        private static bool IsValid(Reminder reminder)
        {
            if (reminder == null || string.IsNullOrWhiteSpace(reminder.Title)) return false;
            if (string.IsNullOrWhiteSpace(reminder.Id)) reminder.Id = Guid.NewGuid().ToString("D");
            return reminder.Occurrence > DateTime.MinValue;
        }
    }
}
