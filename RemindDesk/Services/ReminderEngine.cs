using System;
using System.Collections.Generic;
using System.Linq;
using RemindDesk.Models;

namespace RemindDesk.Services
{
    public sealed class ReminderEvaluation
    {
        public List<Reminder> ActiveReminders { get; set; } = new List<Reminder>();
        public List<Reminder> AlertingReminders { get; set; } = new List<Reminder>();
        public bool ShouldShowWindow { get; set; }
        public bool Changed { get; set; }
    }

    public sealed class ReminderEngine
    {
        public ReminderEvaluation Evaluate(IEnumerable<Reminder> reminders, DateTime now)
        {
            ReminderEvaluation result = new ReminderEvaluation();
            foreach (Reminder reminder in reminders)
            {
                int dueStage = GetDueStage(reminder, now);
                bool newScheduledAlert = dueStage > reminder.LastAlertStage;
                bool snoozeExpired = reminder.SnoozeUntil.HasValue && reminder.SnoozeUntil.Value <= now;

                if (newScheduledAlert)
                {
                    reminder.LastAlertStage = dueStage;
                    reminder.SnoozeUntil = null;
                    result.ShouldShowWindow = true;
                    result.Changed = true;
                }
                else if (snoozeExpired)
                {
                    reminder.SnoozeUntil = null;
                    result.ShouldShowWindow = true;
                    result.Changed = true;
                }

                bool isSnoozed = reminder.SnoozeUntil.HasValue && reminder.SnoozeUntil.Value > now;
                reminder.IsActive = dueStage >= 0;
                reminder.IsAlerting = reminder.IsActive && !isSnoozed;
                reminder.StateDisplay = BuildState(reminder, now, isSnoozed);
                if (reminder.IsActive) result.ActiveReminders.Add(reminder);
                if (reminder.IsAlerting) result.AlertingReminders.Add(reminder);
            }

            result.ActiveReminders = result.ActiveReminders.OrderBy(item => item.Occurrence).ThenBy(item => item.Title, StringComparer.CurrentCultureIgnoreCase).ToList();
            result.AlertingReminders = result.AlertingReminders.OrderBy(item => item.Occurrence).ThenBy(item => item.Title, StringComparer.CurrentCultureIgnoreCase).ToList();
            return result;
        }

        public void Snooze(Reminder reminder, DateTime until)
        {
            reminder.SnoozeUntil = until;
            reminder.IsActive = true;
            reminder.IsAlerting = false;
            reminder.StateDisplay = "Snoozed until " + until.ToString("MMM d 'at' h:mm tt");
        }

        public bool Dismiss(Reminder reminder, DateTime now)
        {
            if (reminder.Repeat == RepeatKind.None) return true;
            DateTime next = reminder.Occurrence;
            do
            {
                next = GetNextOccurrence(reminder, next);
            }
            while (next <= now);
            reminder.Occurrence = next;
            reminder.LastAlertStage = -1;
            reminder.SnoozeUntil = null;
            reminder.IsActive = false;
            reminder.IsAlerting = false;
            reminder.StateDisplay = BuildState(reminder, now, false);
            return false;
        }

        private static int GetDueStage(Reminder reminder, DateTime now)
        {
            if (reminder.NotifyAtEventOnly) return now >= reminder.Occurrence ? 0 : -1;
            if (now >= reminder.Occurrence.AddDays(1)) return 2;
            if (now >= reminder.Occurrence) return 1;
            if (now >= reminder.Occurrence.AddDays(-1)) return 0;
            return -1;
        }

        private static DateTime GetNextOccurrence(Reminder reminder, DateTime from)
        {
            switch (reminder.Repeat)
            {
                case RepeatKind.Daily:
                    return from.AddDays(1);
                case RepeatKind.Weekly:
                    return from.AddDays(7);
                case RepeatKind.Monthly:
                    return CreateMonthlyOccurrence(reminder, from.AddMonths(1));
                case RepeatKind.Yearly:
                    return CreateYearlyOccurrence(reminder, from.Year + 1);
                default:
                    return DateTime.MaxValue;
            }
        }

        private static DateTime CreateMonthlyOccurrence(Reminder reminder, DateTime target)
        {
            int anchorDay = reminder.AnchorDay > 0 ? reminder.AnchorDay : reminder.Occurrence.Day;
            int day = Math.Min(anchorDay, DateTime.DaysInMonth(target.Year, target.Month));
            return new DateTime(target.Year, target.Month, day, reminder.Occurrence.Hour, reminder.Occurrence.Minute, 0);
        }

        private static DateTime CreateYearlyOccurrence(Reminder reminder, int year)
        {
            int month = reminder.AnchorMonth > 0 ? reminder.AnchorMonth : reminder.Occurrence.Month;
            int anchorDay = reminder.AnchorDay > 0 ? reminder.AnchorDay : reminder.Occurrence.Day;
            int day = Math.Min(anchorDay, DateTime.DaysInMonth(year, month));
            return new DateTime(year, month, day, reminder.Occurrence.Hour, reminder.Occurrence.Minute, 0);
        }

        private static string BuildState(Reminder reminder, DateTime now, bool snoozed)
        {
            if (snoozed) return "Snoozed until " + reminder.SnoozeUntil.Value.ToString("MMM d 'at' h:mm tt");
            int dayDifference = (reminder.Occurrence.Date - now.Date).Days;
            if (dayDifference == 1) return "Tomorrow";
            if (dayDifference == 0) return "Today";
            if (dayDifference == -1) return "Yesterday";
            if (dayDifference < -1) return Math.Abs(dayDifference) + " days overdue";
            if (dayDifference < 14) return "In " + dayDifference + " days";
            return reminder.Occurrence.ToString("MMM d, yyyy");
        }
    }
}
