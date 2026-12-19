using System.Globalization;
using System.Text.RegularExpressions;
using static QuickInfo.NodeFactory;

namespace QuickInfo
{
    [Processor("Percent", Order = 10)]
    public class Percent : IProcessor
    {
        // With at most 12 digits before the decimal point no result is too large for a decimal.
        private const string Number = @"([-+]?\d{1,12}(?:\.\d{1,10})?)";
        private const string Sign = @"(?:%|percent|per cent)";
        private const RegexOptions Options = RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

        // 15% of 80
        private static readonly Regex percentOf = new Regex(
            $@"^(?:what is |what's )?{Number}\s*{Sign} of {Number}\??$", Options);

        // 20 is what % of 50
        private static readonly Regex whatPercent = new Regex(
            $@"^{Number} (?:is|as) (?:what |a )?(?:%|percent|percentage|per cent) of {Number}\??$", Options);

        // 80 + 15%
        private static readonly Regex plusPercent = new Regex(
            $@"^{Number}\s*(\+|-|plus|minus)\s*{Number}\s*{Sign}$", Options);

        // % change from 50 to 60
        private static readonly Regex change = new Regex(
            $@"^(?:%|percent|percentage|per cent) (?:change|difference|increase|decrease) from {Number} to {Number}$", Options);

        public object GetResult(Query query)
        {
            if (query.IsHelp)
            {
                return HelpTable(
                    ("15% of 80", "Percentage of a number"),
                    ("20 is what % of 50", ""),
                    ("80 + 15%", "Add or subtract a percentage"),
                    ("% change from 50 to 60", ""));
            }

            var text = GetAnswer(query.OriginalInputTrim);
            if (text == null)
            {
                return null;
            }

            return FixedParagraph(text);
        }

        public static string GetAnswer(string input)
        {
            var match = percentOf.Match(input);
            if (match.Success)
            {
                var percent = Parse(match.Groups[1]);
                var whole = Parse(match.Groups[2]);
                return $"{Format(percent)}% of {Format(whole)} = {Format(percent / 100 * whole)}";
            }

            match = whatPercent.Match(input);
            if (match.Success)
            {
                var part = Parse(match.Groups[1]);
                var whole = Parse(match.Groups[2]);
                if (whole == 0)
                {
                    return null;
                }

                return $"{Format(part)} = {Format(part / whole * 100)}% of {Format(whole)}";
            }

            match = plusPercent.Match(input);
            if (match.Success)
            {
                var whole = Parse(match.Groups[1]);
                var percent = Parse(match.Groups[3]);
                var operation = match.Groups[2].Value.ToLowerInvariant();
                bool isPlus = operation == "+" || operation == "plus";
                var difference = whole * (percent / 100);
                var result = isPlus ? whole + difference : whole - difference;
                return $"{Format(whole)} {(isPlus ? "+" : "-")} {Format(percent)}% = {Format(result)}";
            }

            match = change.Match(input);
            if (match.Success)
            {
                var from = Parse(match.Groups[1]);
                var to = Parse(match.Groups[2]);
                if (from == 0)
                {
                    return null;
                }

                var percent = (to - from) / System.Math.Abs(from) * 100;
                return $"{Format(from)} to {Format(to)} = {(percent > 0 ? "+" : "")}{Format(percent)}%";
            }

            return null;
        }

        private static decimal Parse(Group group)
        {
            return decimal.Parse(group.Value, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);
        }

        // at most 10 decimals, without zeros at the end
        private static string Format(decimal value)
        {
            return value.ToString("0.##########", CultureInfo.InvariantCulture);
        }
    }
}
