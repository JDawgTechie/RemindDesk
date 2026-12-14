using System;
using System.Globalization;
using System.Text.RegularExpressions;
using RemindDesk.Models;

namespace RemindDesk.Services
{
    public sealed class NaturalDateParseResult
    {
        public bool Success { get; private set; }
        public DateTime Value { get; private set; }
        public string Message { get; private set; }
        public RepeatKind? SuggestedRepeat { get; private set; }

        public static NaturalDateParseResult Valid(DateTime value, RepeatKind? suggestedRepeat)
        {
            return new NaturalDateParseResult
            {
                Success = true,
                Value = value,
                Message = value.ToString("dddd, MMMM d, yyyy 'at' h:mm tt", CultureInfo.CurrentCulture),
                SuggestedRepeat = suggestedRepeat
            };
        }

        public static NaturalDateParseResult Invalid(string message)
        {
            return new NaturalDateParseResult { Message = message };
        }
    }

    public static class NaturalDateParser
    {
        private static readonly CultureInfo UsCulture = CultureInfo.GetCultureInfo("en-US");
        private const string YearRemainderPattern = @"(?:(?:oh|zero)\s+(?:one|two|three|four|five|six|seven|eight|nine)|(?:twenty|thirty|forty|fifty|sixty|seventy|eighty|ninety)(?:\s+(?:one|two|three|four|five|six|seven|eight|nine))?|zero|one|two|three|four|five|six|seven|eight|nine|ten|eleven|twelve|thirteen|fourteen|fifteen|sixteen|seventeen|eighteen|nineteen|\d{1,2})";
        private static readonly string[] SmallNumberWords =
        {
            "zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine",
            "ten", "eleven", "twelve", "thirteen", "fourteen", "fifteen", "sixteen", "seventeen", "eighteen", "nineteen"
        };
        private static readonly string[] TensNumberWords =
        {
            string.Empty, string.Empty, "twenty", "thirty", "forty", "fifty", "sixty", "seventy", "eighty", "ninety"
        };
        private static readonly string[] OrdinalWords =
        {
            string.Empty,
            "first", "second", "third", "fourth", "fifth", "sixth", "seventh", "eighth", "ninth", "tenth",
            "eleventh", "twelfth", "thirteenth", "fourteenth", "fifteenth", "sixteenth", "seventeenth", "eighteenth", "nineteenth", "twentieth",
            "twenty first", "twenty second", "twenty third", "twenty fourth", "twenty fifth", "twenty sixth", "twenty seventh", "twenty eighth", "twenty ninth", "thirtieth", "thirty first"
        };
        private static readonly string[] CardinalWords =
        {
            string.Empty,
            "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten",
            "eleven", "twelve", "thirteen", "fourteen", "fifteen", "sixteen", "seventeen", "eighteen", "nineteen", "twenty",
            "twenty one", "twenty two", "twenty three", "twenty four", "twenty five", "twenty six", "twenty seven", "twenty eight", "twenty nine", "thirty",
            "thirty one", "thirty two", "thirty three", "thirty four", "thirty five", "thirty six", "thirty seven", "thirty eight", "thirty nine", "forty",
            "forty one", "forty two", "forty three", "forty four", "forty five", "forty six", "forty seven", "forty eight", "forty nine", "fifty",
            "fifty one", "fifty two", "fifty three", "fifty four", "fifty five", "fifty six", "fifty seven", "fifty eight", "fifty nine"
        };

        public static NaturalDateParseResult Parse(string input, DateTime now, TimeSpan defaultTime)
        {
            if (string.IsNullOrWhiteSpace(input)) return NaturalDateParseResult.Invalid("Enter a date and time");
            string normalized = Normalize(input);
            RepeatKind? suggestedRepeat = ExtractRepeat(ref normalized);
            TimeSpan explicitTime;
            bool hasTime;
            if (!TryExtractTime(ref normalized, out explicitTime, out hasTime)) return NaturalDateParseResult.Invalid("I could not recognize that time");
            bool hasYear = Regex.IsMatch(normalized, @"\b(?:19|20)\d{2}\b") || Regex.IsMatch(normalized, @"\b\d{1,2}[/-]\d{1,2}[/-]\d{2,4}\b");
            DateTime parsed;

            if (TryParseRelative(normalized, now, out parsed))
            {
                parsed = parsed.Date.Add(hasTime ? explicitTime : defaultTime);
                return NaturalDateParseResult.Valid(parsed, suggestedRepeat);
            }

            if (string.IsNullOrWhiteSpace(normalized)) parsed = now.Date;
            else if (TryParseUnorderedNamedDate(normalized, now, out parsed)) { }
            else if (!DateTime.TryParse(normalized, UsCulture, DateTimeStyles.AllowWhiteSpaces, out parsed))
            {
                return NaturalDateParseResult.Invalid("I could not recognize that date");
            }

            parsed = parsed.Date.Add(hasTime ? explicitTime : defaultTime);
            if (!hasYear && parsed.Date < now.Date) parsed = parsed.AddYears(1);
            return NaturalDateParseResult.Valid(parsed, suggestedRepeat);
        }

        private static string Normalize(string input)
        {
            string value = input.Trim().ToLowerInvariant();
            value = Regex.Replace(value, @"\bp\s*\.\s*m\s*\.?", "pm");
            value = Regex.Replace(value, @"\ba\s*\.\s*m\s*\.?", "am");
            value = Regex.Replace(value, @"(?<=\d)(st|nd|rd|th)\b", string.Empty);
            value = Regex.Replace(value, @"(?<=[a-z])-(?=[a-z])", " ");
            value = Regex.Replace(value, @"[,;.!?]+", " ");
            value = Regex.Replace(value, @"\bof\b", " ");
            value = NormalizeSpokenYears(value);
            value = ReplaceNumberWords(value, OrdinalWords);
            value = ReplaceNumberWords(value, CardinalWords);
            value = Regex.Replace(value, @"\s+", " ");
            return value.Trim();
        }

        private static bool TryParseUnorderedNamedDate(string input, DateTime now, out DateTime value)
        {
            const string monthPattern = @"\b(?:january|february|march|april|may|june|july|august|september|october|november|december)\b";
            Match monthMatch = Regex.Match(input, monthPattern);
            if (!monthMatch.Success)
            {
                value = default(DateTime);
                return false;
            }

            int month = DateTime.ParseExact(monthMatch.Value, "MMMM", UsCulture, DateTimeStyles.None).Month;
            Match yearMatch = Regex.Match(input, @"\b(?:19|20)\d{2}\b");
            int year = yearMatch.Success
                ? int.Parse(yearMatch.Value, CultureInfo.InvariantCulture)
                : now.Year;

            string remainder = Regex.Replace(input, monthPattern, " ");
            remainder = Regex.Replace(remainder, @"\b(?:19|20)\d{2}\b", " ");
            Match dayMatch = Regex.Match(remainder, @"\b(?:3[01]|[12]\d|[1-9])\b");
            int day;
            if (!dayMatch.Success || !int.TryParse(dayMatch.Value, NumberStyles.None, CultureInfo.InvariantCulture, out day) ||
                day > DateTime.DaysInMonth(year, month))
            {
                value = default(DateTime);
                return false;
            }

            value = new DateTime(year, month, day);
            return true;
        }

        private static string NormalizeSpokenYears(string value)
        {
            value = Regex.Replace(
                value,
                @"\btwo\s+thousand(?:\s+and)?(?:\s+(?<remainder>" + YearRemainderPattern + @"))?\b",
                match =>
                {
                    int remainder;
                    return !match.Groups["remainder"].Success || !TryParseNumberPhrase(match.Groups["remainder"].Value, out remainder)
                        ? "2000"
                        : (2000 + remainder).ToString(CultureInfo.InvariantCulture);
                });

            return Regex.Replace(
                value,
                @"\btwenty\s+(?<remainder>" + YearRemainderPattern + @")\b(?!\s*(?:am|pm)\b)",
                match =>
                {
                    int remainder;
                    return TryParseNumberPhrase(match.Groups["remainder"].Value, out remainder)
                        ? (2000 + remainder).ToString(CultureInfo.InvariantCulture)
                        : match.Value;
                });
        }

        private static bool TryParseNumberPhrase(string value, out int number)
        {
            string normalized = Regex.Replace(value.Trim().ToLowerInvariant(), @"\s+", " ");
            if (int.TryParse(normalized, NumberStyles.None, CultureInfo.InvariantCulture, out number))
            {
                return number >= 0 && number <= 99;
            }

            if (normalized.StartsWith("oh ", StringComparison.Ordinal) || normalized.StartsWith("zero ", StringComparison.Ordinal))
            {
                normalized = normalized.Substring(normalized.IndexOf(' ') + 1);
            }

            int small = Array.IndexOf(SmallNumberWords, normalized);
            if (small >= 0)
            {
                number = small;
                return true;
            }

            for (int tens = 2; tens < TensNumberWords.Length; tens++)
            {
                string tensWord = TensNumberWords[tens];
                if (string.Equals(normalized, tensWord, StringComparison.Ordinal))
                {
                    number = tens * 10;
                    return true;
                }

                if (!normalized.StartsWith(tensWord + " ", StringComparison.Ordinal)) continue;
                string unitWord = normalized.Substring(tensWord.Length + 1);
                int unit = Array.IndexOf(SmallNumberWords, unitWord);
                if (unit >= 1 && unit <= 9)
                {
                    number = tens * 10 + unit;
                    return true;
                }
            }

            number = 0;
            return false;
        }

        private static string ReplaceNumberWords(string value, string[] words)
        {
            for (int number = words.Length - 1; number >= 1; number--)
            {
                string pattern = @"\b" + Regex.Escape(words[number]).Replace(@"\ ", @"[\s-]+") + @"\b";
                value = Regex.Replace(value, pattern, number.ToString(CultureInfo.InvariantCulture));
            }
            return value;
        }

        private static RepeatKind? ExtractRepeat(ref string input)
        {
            RepeatKind repeat;
            string pattern;
            string verb = @"(?:(?:repeat(?:s|ed|ing)?|recur(?:s|red|ring)?)\s+)?";
            if (Regex.IsMatch(input, @"\b" + verb + @"(?:daily|everyday|every\s+day|each\s+day|once\s+a\s+day)\b"))
            {
                repeat = RepeatKind.Daily;
                pattern = @"\b" + verb + @"(?:daily|everyday|every\s+day|each\s+day|once\s+a\s+day)\b";
            }
            else if (Regex.IsMatch(input, @"\b" + verb + @"(?:weekly|every\s+week|each\s+week|once\s+a\s+week)\b"))
            {
                repeat = RepeatKind.Weekly;
                pattern = @"\b" + verb + @"(?:weekly|every\s+week|each\s+week|once\s+a\s+week)\b";
            }
            else if (Regex.IsMatch(input, @"\b" + verb + @"(?:monthly|every\s+month|each\s+month|once\s+a\s+month)\b"))
            {
                repeat = RepeatKind.Monthly;
                pattern = @"\b" + verb + @"(?:monthly|every\s+month|each\s+month|once\s+a\s+month)\b";
            }
            else if (Regex.IsMatch(input, @"\b" + verb + @"(?:annual|annually|yearly|every\s+year|each\s+year|once\s+a\s+year)\b"))
            {
                repeat = RepeatKind.Yearly;
                pattern = @"\b" + verb + @"(?:annual|annually|yearly|every\s+year|each\s+year|once\s+a\s+year)\b";
            }
            else
            {
                return null;
            }

            input = Regex.Replace(input, pattern, " ");
            input = Regex.Replace(input, @"\s+", " ").Trim();
            return repeat;
        }

        private static bool TryExtractTime(ref string input, out TimeSpan time, out bool found)
        {
            Match match = Regex.Match(input, @"(?:\bat\s+)?\b(?<hour>\d{1,2})(?:(?::|\s+)(?<minute>\d{1,2}))?\s*(?<ampm>am|pm)\b");
            if (!match.Success) match = Regex.Match(input, @"\bat\s+(?<hour>\d{1,2}):(?<minute>\d{2})\b");
            if (!match.Success)
            {
                time = default(TimeSpan);
                found = false;
                return true;
            }

            int hour;
            int minute = 0;
            if (!int.TryParse(match.Groups["hour"].Value, out hour) || match.Groups["minute"].Success && !int.TryParse(match.Groups["minute"].Value, out minute))
            {
                time = default(TimeSpan);
                found = true;
                return false;
            }
            string amPm = match.Groups["ampm"].Value;
            if (!string.IsNullOrEmpty(amPm))
            {
                if (hour < 1 || hour > 12 || minute > 59)
                {
                    time = default(TimeSpan);
                    found = true;
                    return false;
                }
                if (hour == 12) hour = 0;
                if (string.Equals(amPm, "pm", StringComparison.OrdinalIgnoreCase)) hour += 12;
            }
            else if (hour > 23 || minute > 59)
            {
                time = default(TimeSpan);
                found = true;
                return false;
            }
            time = new TimeSpan(hour, minute, 0);
            found = true;
            input = (input.Substring(0, match.Index) + " " + input.Substring(match.Index + match.Length)).Trim();
            input = Regex.Replace(input, @"\s+", " ");
            return true;
        }

        private static bool TryParseRelative(string input, DateTime now, out DateTime value)
        {
            Match match = Regex.Match(input, @"^(today|tomorrow)(?:\s+(?:at\s+)?(.+))?$");
            if (match.Success)
            {
                value = string.Equals(match.Groups[1].Value, "tomorrow", StringComparison.OrdinalIgnoreCase) ? now.Date.AddDays(1) : now.Date;
                DateTime time;
                if (match.Groups[2].Success && DateTime.TryParse(match.Groups[2].Value, UsCulture, DateTimeStyles.AllowWhiteSpaces, out time)) value = value.Add(time.TimeOfDay);
                return true;
            }

            match = Regex.Match(input, @"^next\s+(monday|tuesday|wednesday|thursday|friday|saturday|sunday)(?:\s+(?:at\s+)?(.+))?$");
            if (match.Success)
            {
                DayOfWeek day;
                if (!Enum.TryParse(match.Groups[1].Value, true, out day))
                {
                    value = default(DateTime);
                    return false;
                }
                int days = ((int)day - (int)now.DayOfWeek + 7) % 7;
                if (days == 0) days = 7;
                value = now.Date.AddDays(days);
                DateTime time;
                if (match.Groups[2].Success && DateTime.TryParse(match.Groups[2].Value, UsCulture, DateTimeStyles.AllowWhiteSpaces, out time)) value = value.Add(time.TimeOfDay);
                return true;
            }

            value = default(DateTime);
            return false;
        }
    }
}
