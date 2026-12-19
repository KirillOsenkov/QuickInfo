using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Text.RegularExpressions;
using static QuickInfo.NodeFactory;

namespace QuickInfo
{
    /// <summary>
    /// Formats a number or a date with a .NET format string: "format 1234.5 N2" is 1,234.50,
    /// "now:yyyy-MM-dd" is the date of today. "format" alone lists the format specifiers.
    /// The invariant culture is used.
    /// </summary>
    [Processor(".NET format", Order = 10)]
    public class DotNetFormat : IProcessor
    {
        private const RegexOptions Options = RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

        private const string Number = @"[-+]?\d+(?:\.\d+)?(?:e[-+]?\d+)?";
        private const string Date = @"now|utcnow|today|\d{4}-\d{1,2}-\d{1,2}(?:[ T]\d{1,2}:\d{2}(?::\d{2})?)?";

        // format 1234.5 N2, format now yyyy-MM-dd
        private static readonly Regex formatQuery = new Regex(
            $@"^format\s+(?<value>{Number}|{Date})\s+(?<format>.+)$", Options);

        // 1234.5:N2, now:yyyy-MM-dd, as in an interpolated string of C#
        private static readonly Regex colonQuery = new Regex(
            $@"^(?<value>{Number}|now|utcnow|today):(?<format>.+)$", Options);

        // A standard numeric format: a letter and a precision. After a number and a colon only such a
        // format or a format with "#" or "0" and another character is read: "10:30" is a time.
        private static readonly Regex standardNumericFormat = new Regex(@"^[cdefgnprx]\d{0,2}$", Options);

        private static readonly HashSet<string> tableTriggers = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "format",
            "format strings",
            "format string",
            ".net format",
            ".net format strings",
            "tostring"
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
                    ("format 1234.5 N2", "Number with a .NET format string"),
                    ("format 255 X4", ""),
                    ("now:yyyy-MM-dd HH:mm", "Date with a .NET format string"),
                    ("format", "Table of .NET format strings"));
            }

            var input = query.OriginalInputTrim;
            if (tableTriggers.Contains(input))
            {
                return Table(now);
            }

            if (input.Length < 3 || input.Length > 100)
            {
                return null;
            }

            var match = formatQuery.Match(input);
            bool isColonQuery = false;
            if (!match.Success)
            {
                match = colonQuery.Match(input);
                isColonQuery = true;
            }

            if (!match.Success)
            {
                return null;
            }

            var value = match.Groups["value"].Value;
            var format = match.Groups["format"].Value.Trim();
            if (format.Length == 0)
            {
                return null;
            }

            string text;
            if (TryGetDate(value, now, out var date))
            {
                text = Format(date, format);
            }
            else
            {
                // A format for a number is a standard format or has a placeholder for a digit:
                // other text is displayed as it is, whatever the number.
                if (!standardNumericFormat.IsMatch(format) && !IsCustomNumericFormat(format, requireOtherCharacter: isColonQuery))
                {
                    return null;
                }

                text = FormatNumber(value, format);
            }

            if (text == null)
            {
                return null;
            }

            return FixedParagraph(text);
        }

        private static bool IsCustomNumericFormat(string format, bool requireOtherCharacter)
        {
            bool hasPlaceholder = format.IndexOf('#') != -1 || format.IndexOf('0') != -1;
            bool hasOtherCharacter = false;
            foreach (char c in format)
            {
                if (c < '0' || c > '9')
                {
                    hasOtherCharacter = true;
                }
            }

            return hasPlaceholder && (hasOtherCharacter || !requireOtherCharacter);
        }

        private static bool TryGetDate(string value, DateTimeOffset now, out DateTimeOffset date)
        {
            switch (value.ToLowerInvariant())
            {
                case "now":
                case "utcnow":
                    date = now;
                    return true;
                case "today":
                    date = new DateTimeOffset(now.Year, now.Month, now.Day, 0, 0, 0, now.Offset);
                    return true;
            }

            return DateAndTime.TryParseDateTime(value, out date, out _);
        }

        /// <summary>
        /// Returns null if the text is not a format string.
        /// </summary>
        private static string Format(DateTimeOffset date, string format)
        {
            try
            {
                // one character is a standard format, and "%d" is the custom format of one character
                return date.ToString(format, CultureInfo.InvariantCulture);
            }
            catch (FormatException)
            {
                return null;
            }
        }

        private static string FormatNumber(string value, string format)
        {
            var culture = CultureInfo.InvariantCulture;
            try
            {
                // The formats D and X are for integers only. An integer is a BigInteger, which has no limit.
                if (BigInteger.TryParse(value, NumberStyles.AllowLeadingSign, culture, out var integer))
                {
                    char specifier = char.ToUpperInvariant(format[0]);
                    if ((specifier == 'D' || specifier == 'X') && standardNumericFormat.IsMatch(format))
                    {
                        // A long is formatted as in C#. A BigInteger writes 255 as "0FF" in hex.
                        if (integer >= long.MinValue && integer <= long.MaxValue)
                        {
                            return ((long)integer).ToString(format, culture);
                        }

                        var text = integer.ToString(format, culture);
                        return specifier == 'X' && integer.Sign > 0 && text.Length > 1 && text[0] == '0' ? text.Substring(1) : text;
                    }
                }

                if (double.TryParse(value, NumberStyles.Float, culture, out var number))
                {
                    return number.ToString(format, culture);
                }
            }
            catch (FormatException)
            {
            }

            return null;
        }

        private static object Table(DateTimeOffset now)
        {
            var culture = CultureInfo.InvariantCulture;
            const double number = 1234.5678;
            var date = now;

            var result = new List<object>();

            result.Add(SectionHeader("Numbers: 1234.5678"));
            result.Add(Rows(
                (specifier: "C", description: "currency", example: number.ToString("C", culture)),
                ("E", "exponent", number.ToString("E", culture)),
                ("F2", "fixed number of decimals", number.ToString("F2", culture)),
                ("G", "general, the shorter of F and E", number.ToString("G", culture)),
                ("N2", "decimals and separators of thousands", number.ToString("N2", culture)),
                ("P1", "percent of 0.256", 0.256.ToString("P1", culture)),
                ("R", "the digits that give the same number when they are read", number.ToString("R", culture)),
                ("D6", "integer 255 with leading zeros", 255.ToString("D6", culture)),
                ("X4", "integer 255 in hex", 255.ToString("X4", culture)),
                ("0.00", "a digit, or 0", number.ToString("0.00", culture)),
                ("#,##0.#", "a digit, or nothing; a comma for separators", number.ToString("#,##0.#", culture)),
                ("0.0%", "percent of 0.256", 0.256.ToString("0.0%", culture)),
                ("0.###E+0", "exponent", number.ToString("0.###E+0", culture)),
                ("+0;-0;zero", "sections for positive, negative and zero", number.ToString("+0;-0;zero", culture))));

            result.Add(SectionHeader("Dates: now (UTC)"));
            result.Add(Rows(
                ("d", "short date", date.ToString("d", culture)),
                ("D", "long date", date.ToString("D", culture)),
                ("t", "short time", date.ToString("t", culture)),
                ("T", "long time", date.ToString("T", culture)),
                ("g", "short date and short time", date.ToString("g", culture)),
                ("G", "short date and long time", date.ToString("G", culture)),
                ("f", "long date and short time", date.ToString("f", culture)),
                ("F", "long date and long time", date.ToString("F", culture)),
                ("M", "month and day", date.ToString("M", culture)),
                ("Y", "year and month", date.ToString("Y", culture)),
                ("O", "ISO 8601, round-trip", date.ToString("O", culture)),
                ("s", "ISO 8601, sortable", date.ToString("s", culture)),
                ("u", "universal, sortable", date.ToString("u", culture)),
                ("R", "RFC 1123", date.ToString("R", culture))));

            result.Add(SectionHeader("Parts of a custom date format"));
            result.Add(Rows(
                ("yyyy", "year", date.ToString("yyyy", culture)),
                ("yy", "year, two digits", date.ToString("yy", culture)),
                ("MMMM", "name of the month", date.ToString("MMMM", culture)),
                ("MMM", "short name of the month", date.ToString("MMM", culture)),
                ("MM", "month, two digits", date.ToString("MM", culture)),
                ("dddd", "name of the day", date.ToString("dddd", culture)),
                ("ddd", "short name of the day", date.ToString("ddd", culture)),
                ("dd", "day, two digits", date.ToString("dd", culture)),
                ("HH", "hour from 00 to 23", date.ToString("HH", culture)),
                ("hh", "hour from 01 to 12", date.ToString("hh", culture)),
                ("mm", "minute", date.ToString("mm", culture)),
                ("ss", "second", date.ToString("ss", culture)),
                ("fff", "milliseconds", date.ToString("fff", culture)),
                ("tt", "AM or PM", date.ToString("tt", culture)),
                ("zzz", "offset from UTC", date.ToString("zzz", culture)),
                ("K", "time zone", date.UtcDateTime.ToString("%K", culture)),
                ("yyyy-MM-dd HH:mm:ss", "", date.ToString("yyyy-MM-dd HH:mm:ss", culture)),
                ("ddd, d MMM yyyy h:mm tt", "", date.ToString("ddd, d MMM yyyy h:mm tt", culture))));

            return result;
        }

        private static Node Rows(params (string specifier, string description, string example)[] rows)
        {
            var list = new List<object>();
            foreach (var row in rows)
            {
                list.Add(new Node
                {
                    Kind = NodeKinds.Row,
                    List = new object[]
                    {
                        new Node { Kind = NodeKinds.Cell, Style = NodeStyles.Fixed, Text = row.specifier },
                        new Node { Kind = NodeKinds.Cell, Style = NodeStyles.Fixed, Text = row.example },
                        new Node { Kind = NodeKinds.Cell, Style = NodeStyles.Label, Text = row.description },
                    }
                });
            }

            return new Node
            {
                Kind = NodeKinds.Table,
                List = list
            };
        }
    }
}
