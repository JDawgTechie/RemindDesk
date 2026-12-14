using System;
using System.Globalization;
using System.Xml.Serialization;

namespace RemindDesk.Models
{
    public enum RepeatKind
    {
        None,
        Daily,
        Weekly,
        Monthly,
        Yearly
    }

    [Serializable]
    public sealed class Reminder
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("D");
        public string Title { get; set; } = string.Empty;
        public string Body { get; set; } = string.Empty;
        public DateTime Occurrence { get; set; }
        public int AnchorMonth { get; set; }
        public int AnchorDay { get; set; }
        public RepeatKind Repeat { get; set; }
        public bool NotifyAtEventOnly { get; set; }
        public int LastAlertStage { get; set; } = -1;
        public DateTime? SnoozeUntil { get; set; }

        [XmlIgnore]
        public bool IsActive { get; set; }

        [XmlIgnore]
        public bool IsAlerting { get; set; }

        [XmlIgnore]
        public string StateDisplay { get; set; } = string.Empty;

        [XmlIgnore]
        public string OccurrenceDisplay
        {
            get { return Occurrence.ToString("dddd, MMMM d, yyyy 'at' h:mm tt", CultureInfo.CurrentCulture); }
        }

        [XmlIgnore]
        public string ListDateDisplay
        {
            get { return Occurrence.ToString("MMM d, yyyy  |  h:mm tt", CultureInfo.CurrentCulture); }
        }

        [XmlIgnore]
        public string RepeatDisplay
        {
            get
            {
                switch (Repeat)
                {
                    case RepeatKind.Daily: return "Daily";
                    case RepeatKind.Weekly: return "Weekly";
                    case RepeatKind.Monthly: return "Monthly";
                    case RepeatKind.Yearly: return "Yearly";
                    default: return "Does Not Repeat";
                }
            }
        }

        [XmlIgnore]
        public string AlertPlanDisplay
        {
            get { return NotifyAtEventOnly ? "At the event time only" : "Day before, day of and day after"; }
        }

        public Reminder Clone()
        {
            return new Reminder
            {
                Id = Id,
                Title = Title,
                Body = Body,
                Occurrence = Occurrence,
                AnchorMonth = AnchorMonth,
                AnchorDay = AnchorDay,
                Repeat = Repeat,
                NotifyAtEventOnly = NotifyAtEventOnly,
                LastAlertStage = LastAlertStage,
                SnoozeUntil = SnoozeUntil
            };
        }
    }
}
