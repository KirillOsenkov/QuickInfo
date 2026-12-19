using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using static QuickInfo.NodeFactory;

namespace QuickInfo
{
    /// <summary>
    /// Describes a cron expression of five fields (minute, hour, day of month, month, day of week)
    /// in words and lists the next times that it stands for: "*/5 * * * *", "0 9 * * MON-FRI".
    /// </summary>
    [Processor("Cron", Order = 10)]
    public class Cron : IProcessor
    {
        private static readonly string[] monthNames =
        {
            "January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December"
        };

        private static readonly string[] dayNames =
        {
            "Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday"
        };

        private static readonly Dictionary<string, string> macros = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["@yearly"] = "0 0 1 1 *",
            ["@annually"] = "0 0 1 1 *",
            ["@monthly"] = "0 0 1 * *",
            ["@weekly"] = "0 0 * * 0",
            ["@daily"] = "0 0 * * *",
            ["@midnight"] = "0 0 * * *",
            ["@hourly"] = "0 * * * *",
        };

        private const int NextTimesCount = 5;

        /// <summary>
        /// One of the five fields: the values that it allows.
        /// </summary>
        private sealed class Field
        {
            public bool IsAny;

            // the step of "*/5", or 0
            public int EveryStep;

            public SortedSet<int> Values = new SortedSet<int>();

            public bool Allows(int value) => Values.Contains(value);
        }

        public object GetResult(Query query)
        {
            return GetResult(query, DateTimeOffset.UtcNow);
        }

        /// <param name="now">The current time, which a test replaces with a fixed time.</param>
        public object GetResult(Query query, DateTimeOffset now)
        {
            if (query.IsHelp)
            {
                return HelpTable(
                    ("*/5 * * * *", "Cron expression in words, and its next times"),
                    ("0 9 * * MON-FRI", ""));
            }

            var input = query.OriginalInputTrim;
            if (input.Length < 6 || input.Length > 100)
            {
                return null;
            }

            bool hasPrefix = input.StartsWith("cron ", StringComparison.OrdinalIgnoreCase);
            if (hasPrefix)
            {
                input = input.Substring("cron ".Length).Trim();
            }

            if (macros.TryGetValue(input, out var macro))
            {
                input = macro;
                hasPrefix = true;
            }

            // Five numbers alone are a list of numbers. An expression has a "*", a step, a range,
            // a list or a name in one of its fields, or it follows the word "cron".
            var parts = input.SplitIntoWords();
            if (parts.Count != 5 || (!hasPrefix && parts.All(p => p.All(c => c >= '0' && c <= '9'))))
            {
                return null;
            }

            var minute = Parse(parts[0], 0, 59, null);
            var hour = Parse(parts[1], 0, 23, null);
            var dayOfMonth = Parse(parts[2], 1, 31, null);
            var month = Parse(parts[3], 1, 12, monthNames);
            var dayOfWeek = Parse(parts[4], 0, 7, dayNames);
            if (minute == null || hour == null || dayOfMonth == null || month == null || dayOfWeek == null)
            {
                return null;
            }

            // 7 is Sunday, as 0 is
            if (dayOfWeek.Values.Remove(7))
            {
                dayOfWeek.Values.Add(0);
            }

            var result = new List<object>
            {
                Answer(Describe(minute, hour, dayOfMonth, month, dayOfWeek))
            };

            var times = GetNextTimes(now.UtcDateTime, minute, hour, dayOfMonth, month, dayOfWeek);
            if (times.Count == 0)
            {
                result.Add(Label("No date has this day and month."));
            }
            else
            {
                result.Add(SectionHeader("Next times (UTC)"));
                foreach (var time in times)
                {
                    result.Add(FixedParagraph(time.ToString("ddd yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)));
                }
            }

            return result;
        }

        /// <summary>
        /// Reads a field: "*", "*/5", "3", "1-5", "1-10/2", "MON-FRI" and lists of these separated by commas.
        /// Returns null if the text is not a field.
        /// </summary>
        private static Field Parse(string text, int min, int max, string[] names)
        {
            var field = new Field();
            foreach (var part in text.Split(','))
            {
                if (part.Length == 0)
                {
                    return null;
                }

                string range = part;
                int step = 1;
                int slash = part.IndexOf('/');
                if (slash != -1)
                {
                    if (!int.TryParse(part.Substring(slash + 1), NumberStyles.None, CultureInfo.InvariantCulture, out step) || step < 1 || step > max)
                    {
                        return null;
                    }

                    range = part.Substring(0, slash);
                }

                int first;
                int last;
                if (range == "*")
                {
                    first = min;
                    last = names == dayNames ? 6 : max;
                    if (text == part)
                    {
                        // "*/1" is every value, as "*" is
                        field.IsAny = step == 1;
                        field.EveryStep = step == 1 ? 0 : step;
                    }
                }
                else
                {
                    int dash = range.IndexOf('-');
                    if (dash == -1)
                    {
                        if (!TryParseValue(range, min, max, names, out first))
                        {
                            return null;
                        }

                        // "5/15" is every 15 from 5 to the end
                        last = slash == -1 ? first : max;
                    }
                    else if (!TryParseValue(range.Substring(0, dash), min, max, names, out first) ||
                        !TryParseValue(range.Substring(dash + 1), min, max, names, out last) ||
                        first > last)
                    {
                        return null;
                    }
                }

                for (int value = first; value <= last; value += step)
                {
                    field.Values.Add(value);
                }
            }

            return field;
        }

        private static bool TryParseValue(string text, int min, int max, string[] names, out int value)
        {
            if (int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value))
            {
                return value >= min && value <= max;
            }

            // JAN to DEC and SUN to SAT: the first three letters of a name
            if (names != null && text.Length == 3)
            {
                for (int i = 0; i < names.Length; i++)
                {
                    if (names[i].StartsWith(text, StringComparison.OrdinalIgnoreCase))
                    {
                        value = names == monthNames ? i + 1 : i;
                        return true;
                    }
                }
            }

            return false;
        }

        private static string Describe(Field minute, Field hour, Field dayOfMonth, Field month, Field dayOfWeek)
        {
            string text;
            if (minute.IsAny && hour.IsAny)
            {
                text = "Every minute";
            }
            else if (minute.EveryStep > 0 && hour.IsAny)
            {
                text = $"Every {minute.EveryStep} minutes";
            }
            else if (minute.Values.Count == 1 && hour.Values.Count <= 6 && !hour.IsAny && hour.EveryStep == 0)
            {
                // a few times of the day: "At 09:00 and 18:00"
                text = "At " + Join(hour.Values.Select(h => h.ToString("00") + ":" + minute.Values.Min.ToString("00")));
            }
            else
            {
                string minutes = minute.IsAny ? "Every minute"
                    : minute.EveryStep > 0 ? $"Every {minute.EveryStep} minutes"
                    : "At minute " + Join(minute.Values.Select(m => m.ToString()));
                string hours = hour.IsAny ? "of every hour"
                    : hour.EveryStep > 0 ? $"of every {Ordinal(hour.EveryStep)} hour"
                    : "of hour " + JoinRanges(hour.Values, h => h.ToString());
                text = minutes + " " + hours;
            }

            // If both the day of the month and the day of the week are given, a day that is one of the two is meant.
            var days = new List<string>();
            if (!dayOfMonth.IsAny)
            {
                days.Add(dayOfMonth.EveryStep > 0
                    ? $"on every {Ordinal(dayOfMonth.EveryStep)} day of the month"
                    : "on day " + JoinRanges(dayOfMonth.Values, d => d.ToString()) + " of the month");
            }

            if (!dayOfWeek.IsAny)
            {
                days.Add("on " + JoinRanges(dayOfWeek.Values, d => dayNames[d]));
            }

            if (days.Count > 0)
            {
                text += ", " + string.Join(" or ", days);
            }

            if (!month.IsAny)
            {
                text += month.EveryStep > 0
                    ? $", in every {Ordinal(month.EveryStep)} month"
                    : ", in " + JoinRanges(month.Values, m => monthNames[m - 1]);
            }

            return text;
        }

        private static string Ordinal(int number)
        {
            switch (number)
            {
                case 1:
                    return "";
                case 2:
                    return "2nd";
                case 3:
                    return "3rd";
                default:
                    return number.ToString() + "th";
            }
        }

        // "9", "9 and 17", "9, 12 and 17"
        private static string Join(IEnumerable<string> items)
        {
            var list = items.ToList();
            if (list.Count <= 1)
            {
                return string.Concat(list);
            }

            return string.Join(", ", list.Take(list.Count - 1)) + " and " + list[list.Count - 1];
        }

        // three or more values in a row are a range: "Monday to Friday", "1, 3 and 10 to 15"
        private static string JoinRanges(SortedSet<int> values, Func<int, string> name)
        {
            var parts = new List<string>();
            var list = values.ToList();
            for (int i = 0; i < list.Count; i++)
            {
                int end = i;
                while (end + 1 < list.Count && list[end + 1] == list[end] + 1)
                {
                    end++;
                }

                if (end - i >= 2)
                {
                    parts.Add(name(list[i]) + " to " + name(list[end]));
                    i = end;
                }
                else
                {
                    parts.Add(name(list[i]));
                }
            }

            return Join(parts);
        }

        private static List<DateTime> GetNextTimes(DateTime now, Field minute, Field hour, Field dayOfMonth, Field month, Field dayOfWeek)
        {
            var times = new List<DateTime>();

            // the days of the next 8 years: February 29 is in a leap year only
            var day = now.Date;
            var lastDay = day.AddYears(8);
            for (; day <= lastDay && times.Count < NextTimesCount; day = day.AddDays(1))
            {
                if (!month.Allows(day.Month))
                {
                    continue;
                }

                bool isDayOfMonth = dayOfMonth.Allows(day.Day);
                bool isDayOfWeek = dayOfWeek.Allows((int)day.DayOfWeek);
                bool isDay = dayOfMonth.IsAny || dayOfWeek.IsAny
                    ? isDayOfMonth && isDayOfWeek
                    : isDayOfMonth || isDayOfWeek;
                if (!isDay)
                {
                    continue;
                }

                foreach (int h in hour.Values)
                {
                    foreach (int m in minute.Values)
                    {
                        var time = day.AddHours(h).AddMinutes(m);
                        if (time > now && times.Count < NextTimesCount)
                        {
                            times.Add(time);
                        }
                    }
                }
            }

            return times;
        }
    }
}
