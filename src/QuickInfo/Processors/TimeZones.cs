using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using static QuickInfo.NodeFactory;

namespace QuickInfo
{
    /// <summary>
    /// The time in another time zone: "3pm PST in CET", "2026-12-25 10:00 Tokyo in Seattle", "time in Tokyo".
    /// A zone is an abbreviation (PST), a city (Tokyo), an offset (UTC+2) or an IANA name (Europe/Berlin).
    /// </summary>
    [Processor("Time zone", Order = 10)]
    public class TimeZones : IProcessor
    {
        private const RegexOptions Options = RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

        // time in Tokyo, Tokyo time
        private static readonly Regex currentTime = new Regex(
            @"^(?:(?:current |what )?time(?: now| is it)?|now)\s+in\s+(?<zone>.+?)\??$|^(?<zone>.+?)\s+time(?: now)?$", Options);

        // 3pm PST in CET, 15:30 Berlin to Tokyo, 2026-12-25 10:00 UTC in Seattle, 10:00 in Tokyo
        private static readonly Regex conversion = new Regex(
            @"^(?:(?<date>\d{4}-\d{2}-\d{2})[ T])?(?:(?<hour>\d{1,2})(?::(?<minute>\d{2}))?\s*(?<half>am|pm)?|(?<word>noon|midnight|now))(?:\s+(?<from>.+?))?\s+(?:in|to)\s+(?<to>.+?)$", Options);

        // UTC+2, GMT-5, UTC+05:30
        private static readonly Regex offset = new Regex(@"^(?:utc|gmt)\s*([+-])(\d{1,2})(?::?(\d{2}))?$", Options);

        // An abbreviation stands for the zone that uses it, with its summer time: "PST" in July is
        // Pacific Daylight Time. The offset from UTC is displayed with each time.
        private static readonly Dictionary<string, string> zones = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["PST"] = "America/Los_Angeles", ["PDT"] = "America/Los_Angeles", ["PT"] = "America/Los_Angeles", ["Pacific"] = "America/Los_Angeles",
            ["MST"] = "America/Denver", ["MDT"] = "America/Denver", ["MT"] = "America/Denver", ["Mountain"] = "America/Denver",
            ["CST"] = "America/Chicago", ["CDT"] = "America/Chicago", ["CT"] = "America/Chicago", ["Central"] = "America/Chicago",
            ["EST"] = "America/New_York", ["EDT"] = "America/New_York", ["ET"] = "America/New_York", ["Eastern"] = "America/New_York",
            ["AKST"] = "America/Anchorage", ["AKDT"] = "America/Anchorage", ["Alaska"] = "America/Anchorage", ["Anchorage"] = "America/Anchorage",
            ["HST"] = "Pacific/Honolulu", ["Hawaii"] = "Pacific/Honolulu", ["Honolulu"] = "Pacific/Honolulu",
            ["BST"] = "Europe/London", ["UK"] = "Europe/London", ["London"] = "Europe/London",
            ["WET"] = "Europe/Lisbon", ["WEST"] = "Europe/Lisbon", ["Lisbon"] = "Europe/Lisbon",
            ["CET"] = "Europe/Berlin", ["CEST"] = "Europe/Berlin", ["Berlin"] = "Europe/Berlin", ["Germany"] = "Europe/Berlin", ["Munich"] = "Europe/Berlin",
            ["EET"] = "Europe/Helsinki", ["EEST"] = "Europe/Helsinki", ["Helsinki"] = "Europe/Helsinki",
            ["MSK"] = "Europe/Moscow", ["Moscow"] = "Europe/Moscow",
            ["IST"] = "Asia/Kolkata", ["India"] = "Asia/Kolkata", ["Delhi"] = "Asia/Kolkata", ["New Delhi"] = "Asia/Kolkata", ["Mumbai"] = "Asia/Kolkata", ["Bangalore"] = "Asia/Kolkata", ["Hyderabad"] = "Asia/Kolkata",
            ["SGT"] = "Asia/Singapore", ["Singapore"] = "Asia/Singapore",
            ["HKT"] = "Asia/Hong_Kong", ["Hong Kong"] = "Asia/Hong_Kong",
            ["JST"] = "Asia/Tokyo", ["Tokyo"] = "Asia/Tokyo", ["Japan"] = "Asia/Tokyo",
            ["KST"] = "Asia/Seoul", ["Seoul"] = "Asia/Seoul", ["Korea"] = "Asia/Seoul",
            ["AEST"] = "Australia/Sydney", ["AEDT"] = "Australia/Sydney", ["Sydney"] = "Australia/Sydney", ["Melbourne"] = "Australia/Melbourne",
            ["Brisbane"] = "Australia/Brisbane", ["Perth"] = "Australia/Perth",
            ["NZST"] = "Pacific/Auckland", ["NZDT"] = "Pacific/Auckland", ["Auckland"] = "Pacific/Auckland", ["New Zealand"] = "Pacific/Auckland",

            ["Seattle"] = "America/Los_Angeles", ["Redmond"] = "America/Los_Angeles", ["Portland"] = "America/Los_Angeles",
            ["San Francisco"] = "America/Los_Angeles", ["Los Angeles"] = "America/Los_Angeles", ["Las Vegas"] = "America/Los_Angeles",
            ["Vancouver"] = "America/Vancouver", ["Phoenix"] = "America/Phoenix", ["Denver"] = "America/Denver", ["Salt Lake City"] = "America/Denver",
            ["Chicago"] = "America/Chicago", ["Dallas"] = "America/Chicago", ["Houston"] = "America/Chicago", ["Austin"] = "America/Chicago",
            ["Mexico City"] = "America/Mexico_City",
            ["New York"] = "America/New_York", ["Boston"] = "America/New_York", ["Washington"] = "America/New_York", ["Miami"] = "America/New_York", ["Atlanta"] = "America/New_York",
            ["Toronto"] = "America/Toronto", ["Sao Paulo"] = "America/Sao_Paulo", ["Buenos Aires"] = "America/Argentina/Buenos_Aires",
            ["Dublin"] = "Europe/Dublin", ["Paris"] = "Europe/Paris", ["France"] = "Europe/Paris", ["Madrid"] = "Europe/Madrid", ["Barcelona"] = "Europe/Madrid",
            ["Amsterdam"] = "Europe/Amsterdam", ["Brussels"] = "Europe/Brussels", ["Zurich"] = "Europe/Zurich", ["Vienna"] = "Europe/Vienna",
            ["Rome"] = "Europe/Rome", ["Prague"] = "Europe/Prague", ["Warsaw"] = "Europe/Warsaw", ["Stockholm"] = "Europe/Stockholm",
            ["Oslo"] = "Europe/Oslo", ["Copenhagen"] = "Europe/Copenhagen", ["Athens"] = "Europe/Athens", ["Kyiv"] = "Europe/Kiev", ["Kiev"] = "Europe/Kiev",
            ["Istanbul"] = "Europe/Istanbul", ["Cairo"] = "Africa/Cairo", ["Johannesburg"] = "Africa/Johannesburg", ["Lagos"] = "Africa/Lagos", ["Nairobi"] = "Africa/Nairobi",
            ["Tel Aviv"] = "Asia/Jerusalem", ["Jerusalem"] = "Asia/Jerusalem", ["Israel"] = "Asia/Jerusalem", ["Dubai"] = "Asia/Dubai", ["Riyadh"] = "Asia/Riyadh",
            ["Tehran"] = "Asia/Tehran", ["Karachi"] = "Asia/Karachi", ["Dhaka"] = "Asia/Dhaka", ["Bangkok"] = "Asia/Bangkok", ["Jakarta"] = "Asia/Jakarta",
            ["Beijing"] = "Asia/Shanghai", ["Shanghai"] = "Asia/Shanghai", ["Shenzhen"] = "Asia/Shanghai", ["China"] = "Asia/Shanghai",
            ["Taipei"] = "Asia/Taipei", ["Manila"] = "Asia/Manila",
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
                    ("3pm PST in CET", "Time in another time zone"),
                    ("2026-12-25 10:00 Tokyo in Seattle", ""),
                    ("time in Tokyo", "Current time in a time zone"));
            }

            var input = query.OriginalInputTrim;
            if (input.Length < 6 || input.Length > 80)
            {
                return null;
            }

            var match = currentTime.Match(input);
            if (match.Success && TryFindZone(match.Groups["zone"].Value, out var zone, out var label))
            {
                var local = TimeZoneInfo.ConvertTime(now, zone);
                return FixedParagraph(Describe(local) + " " + label);
            }

            match = conversion.Match(input);
            if (match.Success)
            {
                return ConvertTime(match, now);
            }

            return null;
        }

        private static object ConvertTime(Match match, DateTimeOffset now)
        {
            var culture = CultureInfo.InvariantCulture;

            if (!TryFindZone(match.Groups["to"].Value, out var toZone, out var toLabel))
            {
                return null;
            }

            TimeZoneInfo fromZone = TimeZoneInfo.Utc;
            string fromLabel = "UTC";
            bool hasFrom = match.Groups["from"].Success;
            if (hasFrom && !TryFindZone(match.Groups["from"].Value, out fromZone, out fromLabel))
            {
                return null;
            }

            // the day in the first zone: the given date, or today
            var today = TimeZoneInfo.ConvertTime(now, fromZone);
            var date = today.Date;
            if (match.Groups["date"].Success &&
                !DateTime.TryParseExact(match.Groups["date"].Value, "yyyy-MM-dd", culture, DateTimeStyles.None, out date))
            {
                return null;
            }

            int hour;
            int minute = 0;
            if (match.Groups["word"].Success)
            {
                var word = match.Groups["word"].Value.ToLowerInvariant();
                hour = word == "noon" ? 12 : word == "midnight" ? 0 : today.Hour;
                minute = word == "now" ? today.Minute : 0;
            }
            else
            {
                hour = int.Parse(match.Groups["hour"].Value, culture);
                bool hasMinute = match.Groups["minute"].Success;
                if (hasMinute)
                {
                    minute = int.Parse(match.Groups["minute"].Value, culture);
                }

                var half = match.Groups["half"].Value.ToLowerInvariant();
                if (half.Length > 0)
                {
                    if (hour < 1 || hour > 12)
                    {
                        return null;
                    }

                    // 12 am is midnight and 12 pm is noon
                    hour = hour % 12 + (half == "pm" ? 12 : 0);
                }
                else if (!hasFrom && !hasMinute)
                {
                    // "5 in tokyo" is not a time; "5:00 in tokyo" and "5pm in tokyo" are times in UTC
                    return null;
                }

                if (hour > 23 || minute > 59)
                {
                    return null;
                }
            }

            if (date.Year < 2 || date.Year > 9998)
            {
                return null;
            }

            var local = new DateTime(date.Year, date.Month, date.Day, hour, minute, 0, DateTimeKind.Unspecified);

            // An hour is left out when the summer time starts: 02:30 of that day is displayed as 03:30.
            if (fromZone.IsInvalidTime(local))
            {
                local = local.AddHours(1);
            }

            var from = new DateTimeOffset(local, fromZone.GetUtcOffset(local));
            var to = TimeZoneInfo.ConvertTime(from, toZone);

            string answer = $"{from.ToString("HH:mm", culture)} {fromLabel} = {to.ToString("HH:mm", culture)} {toLabel}";
            int days = (to.Date - from.Date).Days;
            if (days != 0)
            {
                answer += days > 0 ? ", the next day" : ", the day before";
            }

            return new object[]
            {
                FixedParagraph(answer),
                NameValueTable(
                    null,
                    right => right.Style = NodeStyles.Fixed,
                    (fromLabel + ":", Describe(from)),
                    (toLabel + ":", Describe(to)),
                    ("UTC:", DateAndTime.ToIsoString(from)))
            };
        }

        // Sat 2026-12-19 21:35 (9:35 PM), UTC+09:00
        private static string Describe(DateTimeOffset time)
        {
            var culture = CultureInfo.InvariantCulture;
            string utcOffset = time.Offset == TimeSpan.Zero
                ? "UTC"
                : "UTC" + (time.Offset < TimeSpan.Zero ? "-" : "+") + time.Offset.ToString(@"hh\:mm", culture);
            return time.ToString("ddd yyyy-MM-dd HH:mm", culture) + " (" + time.ToString("h:mm tt", culture) + "), " + utcOffset;
        }

        /// <summary>
        /// Finds a time zone by an abbreviation, a city, an offset from UTC or an IANA name.
        /// </summary>
        /// <param name="label">The name of the zone to display: the abbreviation or the city as the table has it.</param>
        public static bool TryFindZone(string name, out TimeZoneInfo zone, out string label)
        {
            zone = null;
            label = null;

            name = Regex.Replace(name.Trim(), @"\s+", " ");
            if (name.EndsWith(" time", StringComparison.OrdinalIgnoreCase))
            {
                name = name.Substring(0, name.Length - " time".Length);
            }

            if (name.Length < 1 || name.Length > 40)
            {
                return false;
            }

            if (name.Equals("UTC", StringComparison.OrdinalIgnoreCase) ||
                name.Equals("GMT", StringComparison.OrdinalIgnoreCase) ||
                name.Equals("Z", StringComparison.OrdinalIgnoreCase))
            {
                zone = TimeZoneInfo.Utc;
                label = "UTC";
                return true;
            }

            var match = offset.Match(name);
            if (match.Success)
            {
                int hours = int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture);
                int minutes = match.Groups[3].Success ? int.Parse(match.Groups[3].Value, CultureInfo.InvariantCulture) : 0;
                if (hours > 14 || minutes > 59)
                {
                    return false;
                }

                var span = new TimeSpan(hours, minutes, 0);
                if (match.Groups[1].Value == "-")
                {
                    span = span.Negate();
                }

                label = "UTC" + match.Groups[1].Value + hours.ToString(CultureInfo.InvariantCulture) + (minutes > 0 ? ":" + minutes.ToString("00", CultureInfo.InvariantCulture) : "");
                zone = TimeZoneInfo.CreateCustomTimeZone(label, span, label, label);
                return true;
            }

            string id;
            if (zones.TryGetValue(name, out id))
            {
                // the name as the table has it: "PST", "New York"
                foreach (var key in zones.Keys)
                {
                    if (key.Equals(name, StringComparison.OrdinalIgnoreCase))
                    {
                        label = key;
                        break;
                    }
                }
            }
            else if (name.IndexOf('/') > 0 && Regex.IsMatch(name, @"^[A-Za-z_]+(?:/[A-Za-z_+\-0-9]+){1,2}$"))
            {
                // an IANA name such as Europe/Berlin
                id = name;
                label = name;
            }
            else
            {
                return false;
            }

            try
            {
                zone = TimeZoneInfo.FindSystemTimeZoneById(id);
                return true;
            }
            catch (TimeZoneNotFoundException)
            {
                // the computer does not have the zone, or it has only the Windows names of zones
            }
            catch (InvalidTimeZoneException)
            {
            }

            return false;
        }
    }
}
