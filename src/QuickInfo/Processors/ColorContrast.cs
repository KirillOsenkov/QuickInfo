using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using static QuickInfo.NodeFactory;

namespace QuickInfo
{
    /// <summary>
    /// The contrast ratio of two colors and the WCAG levels that it meets: "#fff on #777", "white on navy".
    /// </summary>
    [Processor("Color contrast", Order = 10)]
    public class ColorContrast : IProcessor
    {
        private static readonly Regex pattern = new Regex(
            @"^(?:contrast\s+(?:of\s+)?)?(.+?)\s+(?:on|vs\.?|against|and)\s+(.+)$",
            RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public object GetResult(Query query)
        {
            if (query.IsHelp)
            {
                return HelpTable(("#fff on #777", "Contrast ratio of two colors (WCAG)"));
            }

            var input = query.OriginalInputTrim;
            if (input.Length < 7 || input.Length > 100)
            {
                return null;
            }

            var match = pattern.Match(input);
            if (!match.Success ||
                !Color.TryParseColor(match.Groups[1].Value, out var foreground) ||
                !Color.TryParseColor(match.Groups[2].Value, out var background))
            {
                return null;
            }

            double ratio = ColorSpaces.GetContrastRatio(foreground, background);
            var foregroundHex = Color.ToHexColor(foreground);
            var backgroundHex = Color.ToHexColor(background);

            // The WCAG levels are for the exact ratio, and the displayed ratio has two decimals.
            string Level(double minimum) => ratio >= minimum ? "pass" : "fail";

            return new List<object>
            {
                Answer("Contrast ratio: " + ratio.ToString("0.##", CultureInfo.InvariantCulture) + ":1"),
                ColorSample($"{foregroundHex} on {backgroundHex}", foregroundHex, backgroundHex),
                NameValueTable(
                    null,
                    null,
                    ("Text, level AA (4.5:1):", Level(4.5)),
                    ("Text, level AAA (7:1):", Level(7)),
                    ("Large text, level AA (3:1):", Level(3)),
                    ("Large text, level AAA (4.5:1):", Level(4.5)),
                    ("Graphics and controls, level AA (3:1):", Level(3)))
            };
        }
    }
}
