using System;
using System.Collections.Generic;
using System.Xml.Serialization;

namespace RemindDesk.Models
{
    [Serializable]
    [XmlRoot("reminders")]
    public sealed class ReminderCollection
    {
        [XmlElement("reminder")]
        public List<Reminder> Items { get; set; } = new List<Reminder>();
    }
}
