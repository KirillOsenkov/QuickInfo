using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using static QuickInfo.NodeFactory;

namespace QuickInfo
{
    /// <summary>
    /// Displays the version, the variant and the other ways to write a GUID that is pasted.
    /// </summary>
    [Processor("GUID", Order = 10)]
    public class GuidInfo : IProcessor
    {
        // 32 hex digits, with or without the four hyphens, in braces or parentheses or without them
        private static readonly Regex guid = new Regex(
            @"^(?:\{|\()?([0-9a-f]{8})-?([0-9a-f]{4})-?([0-9a-f]{4})-?([0-9a-f]{4})-?([0-9a-f]{12})(?:\}|\))?$",
            RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        // 100-nanosecond intervals from 1582-10-15, the start of the version 1 time, to 1970-01-01
        private const long GregorianToUnixTicks = 0x01B21DD213814000;

        public object GetResult(Query query)
        {
            if (query.IsHelp)
            {
                return HelpTable(("017f22e2-79b0-7cc3-98c4-dc0c0c07398f", "Version, time and formats of a GUID"));
            }

            var input = query.OriginalInputTrim;
            if (input.Length < 32 || input.Length > 38)
            {
                return null;
            }

            var match = guid.Match(input);
            if (!match.Success)
            {
                return null;
            }

            // The hyphens are all present or all absent, and an opening brace has its closing brace.
            int hyphens = input.Length - input.Replace("-", "").Length;
            bool hasBraces = input[0] == '{' || input[0] == '(';
            if ((hyphens != 0 && hyphens != 4) ||
                hasBraces != (input[input.Length - 1] == '}' || input[input.Length - 1] == ')') ||
                (input[0] == '{' && input[input.Length - 1] != '}') ||
                (input[0] == '(' && input[input.Length - 1] != ')'))
            {
                return null;
            }

            var digits = (match.Groups[1].Value + match.Groups[2].Value + match.Groups[3].Value + match.Groups[4].Value + match.Groups[5].Value).ToLowerInvariant();
            var value = Guid.ParseExact(digits, "N");

            var rows = new List<(string, string)>();

            if (value == Guid.Empty)
            {
                rows.Add(("Version:", "Nil GUID (all zeros)"));
            }
            else
            {
                int variantDigit = Convert.ToInt32(digits.Substring(16, 1), 16);
                string variant;
                bool isRfc = false;
                if (variantDigit < 8)
                {
                    variant = "NCS (reserved)";
                }
                else if (variantDigit < 12)
                {
                    variant = "RFC 9562";
                    isRfc = true;
                }
                else if (variantDigit < 14)
                {
                    variant = "Microsoft (reserved)";
                }
                else
                {
                    variant = "Reserved";
                }

                if (isRfc)
                {
                    int version = Convert.ToInt32(digits.Substring(12, 1), 16);
                    rows.Add(("Version:", version.ToString(CultureInfo.InvariantCulture) + " (" + GetVersionName(version) + ")"));

                    var time = GetTime(digits, version);
                    if (time != null)
                    {
                        rows.Add(("Time:", time));
                    }
                }

                rows.Add(("Variant:", variant));
            }

            var d = value.ToString("D");
            rows.Add(("Lower case:", d));
            rows.Add(("Upper case:", d.ToUpperInvariant()));
            rows.Add(("Digits only:", value.ToString("N")));
            rows.Add(("Braces:", value.ToString("B")));
            rows.Add(("C#:", "new Guid(\"" + d + "\")"));
            rows.Add(("Struct:", value.ToString("X")));

            return NameValueTable(null, right => right.Style = NodeStyles.Fixed, rows.ToArray());
        }

        private static string GetVersionName(int version)
        {
            switch (version)
            {
                case 1:
                    return "time and node";
                case 2:
                    return "DCE security";
                case 3:
                    return "MD5 hash of a name";
                case 4:
                    return "random";
                case 5:
                    return "SHA-1 hash of a name";
                case 6:
                    return "time and node, sortable";
                case 7:
                    return "Unix time and random";
                case 8:
                    return "custom";
                default:
                    return "unknown";
            }
        }

        /// <summary>
        /// Returns the time that is stored in a GUID of version 1, 6 or 7, or null for another version.
        /// </summary>
        private static string GetTime(string digits, int version)
        {
            long unixMilliseconds;
            if (version == 7)
            {
                // the first 48 bits are milliseconds since 1970
                unixMilliseconds = long.Parse(digits.Substring(0, 12), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);
            }
            else if (version == 1 || version == 6)
            {
                // 60 bits of 100-nanosecond intervals since 1582-10-15. Version 1 stores the low
                // 32 bits first, and version 6 stores the bits from the highest to the lowest.
                string timeDigits = version == 1
                    ? digits.Substring(13, 3) + digits.Substring(8, 4) + digits.Substring(0, 8)
                    : digits.Substring(0, 12) + digits.Substring(13, 3);
                long ticks = long.Parse(timeDigits, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);
                unixMilliseconds = (ticks - GregorianToUnixTicks) / 10000;
            }
            else
            {
                return null;
            }

            if (!DateAndTime.TryGetUnixTime(unixMilliseconds / 1000.0, out var time))
            {
                return null;
            }

            return time.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);
        }
    }
}
