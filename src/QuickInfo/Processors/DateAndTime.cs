using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using static QuickInfo.NodeFactory;

namespace QuickInfo
{
    [Processor("Date and time", Order = 10)]
    public class DateAndTime : IProcessor
    {
        private readonly HashSet<string> utcTriggerStrings = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "utc",
            "time",
            "time in utc"
        };

        private readonly HashSet<string> unixTriggerStrings = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "unix time",
            "unix epoch",
            "posix time",
            "epoch time"
        };

        private const RegexOptions Options = RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

        // a date, or a word for a date; the dates themselves are read by TryParseDate
        private const string Date = @"(today|now|tomorrow|yesterday|\d{4}-\d{1,2}-\d{1,2}|\d{4}/\d{1,2}/\d{1,2}|[a-z]{3,9}\.? \d{1,2},? \d{4}|\d{1,2} [a-z]{3,9}\.?,? \d{4})";
        private const string Unit = @"(day|week|month|year)s?";

        // days until 2027-01-01
        private static readonly Regex until = new Regex(
            $@"^(?:(?:how many |number of )?(day|week|month|year)s? )?(until|till|to|before|since|from|after) {Date}\??$", Options);

        // 2026-12-18 + 90 days
        private static readonly Regex plus = new Regex(
            $@"^{Date}\s*(\+|-|plus|minus)\s*(\d{{1,6}}) ?{Unit}$", Options);

        // 90 days from today, 2 weeks before 2026-12-18
        private static readonly Regex countFrom = new Regex(
            $@"^(\d{{1,6}}) ?{Unit} (from|after|before) {Date}$", Options);

        // 2026-12-18 to 2027-01-01, days between 2026-12-18 and 2027-01-01
        private static readonly Regex between = new Regex(
            $@"^(?:(?:days |time )?(?:between|from) )?{Date} (?:-|to|and|until|till) {Date}$", Options);

        // A number of 9 or 10 digits can be a time in seconds, and one of 12 or 13 digits a time in milliseconds.
        private static readonly Regex unixTime = new Regex(@"^\d{9,10}$|^\d{12,13}$", RegexOptions.Compiled);

        // Only a number that is a time from 1973 to 2100 is displayed as a time:
        // most phone numbers of 10 digits are larger.
        private const long MinUnixTime = 100000000;
        private const long MaxUnixTime = 4102444800;

        private static readonly string[] dateFormats =
        {
            "yyyy-M-d",
            "yyyy/M/d",
            "MMMM d yyyy",
            "MMM d yyyy",
            "d MMMM yyyy",
            "d MMM yyyy",
        };

        private static readonly string[] dateTimeFormats =
        {
            "yyyy-M-d'T'H:mm",
            "yyyy-M-d'T'H:mm:ss",
            "yyyy-M-d'T'H:mm:ss.FFFFFFF",
            "yyyy-M-d H:mm",
            "yyyy-M-d H:mm:ss",
            "yyyy-M-d H:mm:ss.FFFFFFF",
        };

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
                    ("utc", "Current UTC date and time"),
                    ("unix time", "Current UNIX time"),
                    ("1700000000", "UNIX time as a date"),
                    ("2024-03-01 10:00 +02:00", "Date and time in UTC, UNIX time, day of week"),
                    ("days until 2030-01-01", "Days between today and a date"),
                    ("2024-03-01 to 2024-12-25", "Days between two dates"),
                    ("today + 90 days", "Date after a number of days, weeks, months or years"));
            }

            var input = query.OriginalInputTrim;

            if (utcTriggerStrings.Contains(input))
            {
                return ToIsoString(now);
            }

            if (unixTriggerStrings.Contains(input))
            {
                return now.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
            }

            if (input.Length < 3 || input.Length > 64)
            {
                return null;
            }

            if (unixTime.IsMatch(input))
            {
                long number = long.Parse(input, CultureInfo.InvariantCulture);
                bool isMilliseconds = input.Length > 10;
                double seconds = isMilliseconds ? number / 1000.0 : number;
                if (seconds >= MinUnixTime && seconds <= MaxUnixTime && TryGetUnixTime(seconds, out var time))
                {
                    return DescribeTime(time, now, hasTime: true, unixLabel: isMilliseconds ? "UNIX time (ms):" : "UNIX time:", unixText: input);
                }
            }

            var today = new DateTimeOffset(now.Year, now.Month, now.Day, 0, 0, 0, TimeSpan.Zero);

            if (string.Equals(input, "today", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(input, "date", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(input, "now", StringComparison.OrdinalIgnoreCase))
            {
                return DescribeTime(now, now, hasTime: true);
            }

            if (TryParseDateTime(input, out var dateTime, out bool hasTimeOfDay))
            {
                return DescribeTime(dateTime, now, hasTimeOfDay);
            }

            var match = until.Match(input);
            if (match.Success && TryParseDate(match.Groups[3].Value, today, out var date))
            {
                // "days to 2027-01-01" is a question, and "to 2027-01-01" alone is not
                bool hasUnit = match.Groups[1].Success;
                var word = match.Groups[2].Value.ToLowerInvariant();
                if (!hasUnit && (word == "to" || word == "from" || word == "before" || word == "after"))
                {
                    return null;
                }

                return DescribeDifference(today, date);
            }

            match = plus.Match(input);
            if (match.Success && TryParseDate(match.Groups[1].Value, today, out date))
            {
                var operation = match.Groups[2].Value.ToLowerInvariant();
                bool isPlus = operation == "+" || operation == "plus";
                return DescribeSum(date, int.Parse(match.Groups[3].Value, CultureInfo.InvariantCulture), match.Groups[4].Value, isPlus, now);
            }

            match = countFrom.Match(input);
            if (match.Success && TryParseDate(match.Groups[4].Value, today, out date))
            {
                bool isPlus = !string.Equals(match.Groups[3].Value, "before", StringComparison.OrdinalIgnoreCase);
                return DescribeSum(date, int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture), match.Groups[2].Value, isPlus, now);
            }

            match = between.Match(input);
            if (match.Success &&
                TryParseDate(match.Groups[1].Value, today, out var first) &&
                TryParseDate(match.Groups[2].Value, today, out var second))
            {
                return DescribeDifference(first, second);
            }

            return null;
        }

        /// <summary>
        /// 2026-12-19T01:31:12Z: the ISO 8601 text of a time in UTC, which is read the same way in every country.
        /// </summary>
        public static string ToIsoString(DateTimeOffset time)
        {
            return time.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Converts seconds since 1970-01-01 to a time. Returns false for a number outside of the years 1 to 9999.
        /// </summary>
        public static bool TryGetUnixTime(double seconds, out DateTimeOffset time)
        {
            time = default;
            if (double.IsNaN(seconds) || seconds < -62135596800.0 || seconds > 253402300799.0)
            {
                return false;
            }

            time = DateTimeOffset.FromUnixTimeMilliseconds((long)System.Math.Round(seconds * 1000));
            return true;
        }

        /// <summary>
        /// Reads a date, or a date with a time of day and an optional offset from UTC:
        /// "2024-03-01", "March 1, 2024", "2024-03-01 10:00", "2024-03-01T10:00:00+02:00".
        /// A time without an offset is a time in UTC.
        /// </summary>
        public static bool TryParseDateTime(string text, out DateTimeOffset result, out bool hasTimeOfDay)
        {
            hasTimeOfDay = false;
            if (TryParseDate(text, default, out result, allowWords: false))
            {
                return true;
            }

            // The first character of a date with a time is a digit of the year.
            if (text.Length < 12 || text[0] < '0' || text[0] > '9')
            {
                return false;
            }

            hasTimeOfDay = true;
            var culture = CultureInfo.InvariantCulture;

            // the offset: "Z", "UTC", "+02:00" or "-0800" at the end
            var offset = TimeSpan.Zero;
            var body = text;
            var offsetMatch = Regex.Match(text, @"\s*(Z|UTC|GMT|([+-])(\d{2}):?(\d{2}))$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            if (offsetMatch.Success)
            {
                body = text.Substring(0, offsetMatch.Index);
                if (offsetMatch.Groups[2].Success)
                {
                    int hours = int.Parse(offsetMatch.Groups[3].Value, culture);
                    int minutes = int.Parse(offsetMatch.Groups[4].Value, culture);
                    if (hours > 14 || minutes > 59)
                    {
                        return false;
                    }

                    offset = new TimeSpan(hours, minutes, 0);
                    if (offsetMatch.Groups[2].Value == "-")
                    {
                        offset = offset.Negate();
                    }
                }
            }

            if (!DateTime.TryParseExact(body, dateTimeFormats, culture, DateTimeStyles.None, out var dateTime))
            {
                return false;
            }

            // The first and the last day of the calendar cannot be moved by an offset.
            if (dateTime.Year < 2 || dateTime.Year > 9998)
            {
                return false;
            }

            result = new DateTimeOffset(DateTime.SpecifyKind(dateTime, DateTimeKind.Unspecified), offset);
            return true;
        }

        private static bool TryParseDate(string text, DateTimeOffset today, out DateTimeOffset result, bool allowWords = true)
        {
            result = default;

            if (allowWords)
            {
                switch (text.ToLowerInvariant())
                {
                    case "today":
                    case "now":
                        result = today;
                        return true;
                    case "tomorrow":
                        result = today.AddDays(1);
                        return true;
                    case "yesterday":
                        result = today.AddDays(-1);
                        return true;
                }
            }

            // "March 1, 2024" and "1 Mar. 2024" are read without the comma and the period
            var cleaned = text.Replace(",", "").Replace(".", "");
            if (cleaned.Length < 6 || cleaned.Length > 20)
            {
                return false;
            }

            if (!DateTime.TryParseExact(cleaned, dateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            {
                return false;
            }

            if (date.Year < 2 || date.Year > 9998)
            {
                return false;
            }

            result = new DateTimeOffset(date.Year, date.Month, date.Day, 0, 0, 0, TimeSpan.Zero);
            return true;
        }

        private static object DescribeTime(DateTimeOffset time, DateTimeOffset now, bool hasTime, string unixLabel = "UNIX time:", string unixText = null)
        {
            var culture = CultureInfo.InvariantCulture;
            var utc = time.ToUniversalTime();
            var rows = new List<(string, string)>();

            if (hasTime)
            {
                rows.Add(("UTC:", ToIsoString(utc)));
            }
            else
            {
                rows.Add(("Date:", utc.ToString("yyyy-MM-dd", culture)));
            }

            rows.Add(("Day:", utc.ToString("dddd, MMMM d, yyyy", culture)));
            rows.Add((unixLabel, unixText ?? utc.ToUnixTimeSeconds().ToString(culture)));
            rows.Add(("Day of year:", utc.DayOfYear.ToString(culture)));
            rows.Add(("ISO week:", GetIsoWeek(utc.UtcDateTime)));

            var today = new DateTime(now.Year, now.Month, now.Day);
            int days = (utc.UtcDateTime.Date - today).Days;
            rows.Add(("From today (UTC):", days == 0 ? "today" : FormatDays(days, withDirection: true)));

            return NameValueTable(null, right => right.Style = NodeStyles.Fixed, rows.ToArray());
        }

        private static object DescribeDifference(DateTimeOffset first, DateTimeOffset second)
        {
            var culture = CultureInfo.InvariantCulture;

            // the earlier date first
            if (second < first)
            {
                var earlier = second;
                second = first;
                first = earlier;
            }

            int days = (second.UtcDateTime.Date - first.UtcDateTime.Date).Days;
            int absolute = days;

            var result = new List<object>
            {
                Answer(FormatDays(absolute, withDirection: false))
            };

            var rows = new List<(string, string)>
            {
                ("From:", first.ToString("dddd, yyyy-MM-dd", culture)),
                ("To:", second.ToString("dddd, yyyy-MM-dd", culture)),
            };

            if (absolute >= 7)
            {
                int weeks = absolute / 7;
                int rest = absolute % 7;
                rows.Add(("Weeks:", Plural(weeks, "week") + (rest > 0 ? " " + Plural(rest, "day") : "")));
            }

            if (absolute >= 28)
            {
                rows.Add(("Calendar:", GetCalendarDifference(first.UtcDateTime, second.UtcDateTime)));
            }

            result.Add(NameValueTable(null, right => right.Style = NodeStyles.Fixed, rows.ToArray()));
            return result;
        }

        private static object DescribeSum(DateTimeOffset date, int count, string unit, bool isPlus, DateTimeOffset now)
        {
            if (!isPlus)
            {
                count = -count;
            }

            DateTime start = date.UtcDateTime;
            unit = unit.ToLowerInvariant();

            // The calendar has the years 1 to 9999, and DateTime throws an exception for a date outside of it.
            double unitsPerYear = unit == "day" ? 365.25 : unit == "week" ? 365.25 / 7 : unit == "month" ? 12 : 1;
            double year = start.Year + count / unitsPerYear;
            if (year < 3 || year > 9997)
            {
                return null;
            }

            DateTime sum;
            switch (unit)
            {
                case "day":
                    sum = start.AddDays(count);
                    break;
                case "week":
                    sum = start.AddDays(7.0 * count);
                    break;
                case "month":
                    sum = start.AddMonths(count);
                    break;
                default:
                    sum = start.AddYears(count);
                    break;
            }

            return DescribeTime(new DateTimeOffset(sum, TimeSpan.Zero), now, hasTime: false);
        }

        private static string Plural(int count, string unit)
        {
            return count.ToString(CultureInfo.InvariantCulture) + " " + unit + (count == 1 ? "" : "s");
        }

        private static string FormatDays(int days, bool withDirection)
        {
            var text = Plural(System.Math.Abs(days), "day");
            if (!withDirection)
            {
                return text;
            }

            return days > 0 ? "in " + text : text + " ago";
        }

        /// <summary>
        /// "1 year 2 months 3 days": the whole years and months from the earlier date to the later one, and the days that are left.
        /// </summary>
        private static string GetCalendarDifference(DateTime earlier, DateTime later)
        {
            int months = (later.Year - earlier.Year) * 12 + later.Month - earlier.Month;
            if (earlier.AddMonths(months) > later)
            {
                months--;
            }

            int days = (later - earlier.AddMonths(months)).Days;
            var parts = new List<string>();
            if (months >= 12)
            {
                parts.Add(Plural(months / 12, "year"));
            }

            if (months % 12 > 0)
            {
                parts.Add(Plural(months % 12, "month"));
            }

            if (days > 0 || parts.Count == 0)
            {
                parts.Add(Plural(days, "day"));
            }

            return string.Join(" ", parts);
        }

        /// <summary>
        /// The week of ISO 8601: weeks start on Monday, and week 1 is the week with the first Thursday of the year.
        /// </summary>
        private static string GetIsoWeek(DateTime date)
        {
            // the Thursday of the week of the date is in the year that the week belongs to
            int dayOfWeek = ((int)date.DayOfWeek + 6) % 7;
            var thursday = date.Date.AddDays(3 - dayOfWeek);
            int week = (thursday.DayOfYear - 1) / 7 + 1;
            return thursday.Year.ToString(CultureInfo.InvariantCulture) + "-W" + week.ToString("00", CultureInfo.InvariantCulture);
        }
    }
}
