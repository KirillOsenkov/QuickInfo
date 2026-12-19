using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;
using static QuickInfo.NodeFactory;

namespace QuickInfo
{
    /// <summary>
    /// Writes a fraction with Unicode characters: 2/16 is ²⁄₁₆ and ⅛, and 0.125 is ⅛.
    /// </summary>
    [Processor("Fraction", Order = 20)]
    public class Fraction : IProcessor
    {
        private static readonly Regex typedFraction = new Regex(@"^(\d{1,20})\s*/\s*(\d{1,20})$", RegexOptions.Compiled);

        // A fraction with a longer numerator or denominator is not displayed.
        private const int MaxDigits = 20;

        private const string FractionSlash = "\u2044";

        private static readonly Dictionary<(int, int), string> singleCharacters = new Dictionary<(int, int), string>
        {
            [(1, 2)] = "½",
            [(1, 3)] = "⅓",
            [(2, 3)] = "⅔",
            [(1, 4)] = "¼",
            [(3, 4)] = "¾",
            [(1, 5)] = "⅕",
            [(2, 5)] = "⅖",
            [(3, 5)] = "⅗",
            [(4, 5)] = "⅘",
            [(1, 6)] = "⅙",
            [(5, 6)] = "⅚",
            [(1, 7)] = "⅐",
            [(1, 8)] = "⅛",
            [(3, 8)] = "⅜",
            [(5, 8)] = "⅝",
            [(7, 8)] = "⅞",
            [(1, 9)] = "⅑",
            [(1, 10)] = "⅒",
        };

        private const string Superscripts = "⁰¹²³⁴⁵⁶⁷⁸⁹";
        private const string Subscripts = "₀₁₂₃₄₅₆₇₈₉";

        public object GetResult(Query query)
        {
            if (query.IsHelp)
            {
                return HelpTable(
                    ("2/16", "Fraction in Unicode characters: ²⁄₁₆ and ⅛"),
                    ("0.125", "Decimal number as a fraction"));
            }

            var lines = GetFractions(query.OriginalInputTrim);
            if (lines == null)
            {
                return null;
            }

            return Answers(lines.ToArray());
        }

        /// <summary>
        /// Returns the ways to write the value of the input as a fraction, or null if the input
        /// is not a fraction, a decimal number or an expression whose result is a fraction.
        /// </summary>
        public static List<string> GetFractions(string input)
        {
            var lines = new List<string>();

            // the fraction as it is typed, before it is reduced: 2/16
            var match = typedFraction.Match(input);
            if (match.Success)
            {
                var numerator = BigInteger.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
                var denominator = BigInteger.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture);
                if (denominator.IsZero)
                {
                    return null;
                }

                Add(lines, ToUnicode(numerator, denominator));
            }

            if (!ExactExpression.TryEvaluate(input, out var exact))
            {
                return null;
            }

            var value = exact.Value;
            bool isNumberAlone = !exact.HasOperator;
            if (isNumberAlone && !exact.HasDecimalNumber)
            {
                return null;
            }

            if (value.IsInteger)
            {
                // 4/2 is displayed as ⁴⁄₂ and 2, and 1.0 is not displayed
                if (lines.Count == 0)
                {
                    return null;
                }

                lines.Add(value.ToString());
                return lines;
            }

            if (GetDigitCount(value.Numerator) > MaxDigits || GetDigitCount(value.Denominator) > MaxDigits)
            {
                return null;
            }

            if (BigInteger.Abs(value.Numerator) > value.Denominator)
            {
                Add(lines, ToMixedNumber(value));
            }

            Add(lines, ToUnicode(value));

            // 0.3333 is ³³³³⁄₁₀₀₀₀, and it is the number ⅓ rounded to 4 decimals
            if (isNumberAlone && exact.MaxDecimals >= 3)
            {
                var approximation = Approximate(value, exact.MaxDecimals);
                if (approximation != null)
                {
                    Add(lines, "≈ " + (BigInteger.Abs(approximation.Numerator) > approximation.Denominator
                        ? ToMixedNumber(approximation)
                        : ToUnicode(approximation)));
                }
            }

            return lines;
        }

        private static void Add(List<string> lines, string line)
        {
            if (!lines.Contains(line))
            {
                lines.Add(line);
            }
        }

        private static int GetDigitCount(BigInteger value)
        {
            return BigInteger.Abs(value).ToString(CultureInfo.InvariantCulture).Length;
        }

        /// <summary>
        /// Returns the fraction with the smallest denominator that is the given number when it is
        /// rounded to the given number of decimals, or null if that fraction is the number itself.
        /// </summary>
        private static Rational Approximate(Rational value, int decimals)
        {
            // half a unit of the last decimal
            var tolerance = new Rational(BigInteger.One, 2 * BigInteger.Pow(10, decimals));

            // the convergents of the continued fraction, see https://en.wikipedia.org/wiki/Continued_fraction
            // Each convergent is calculated from the two before it. The first two are 0/1 and 1/0.
            BigInteger previousNumerator = BigInteger.Zero;
            BigInteger previousDenominator = BigInteger.One;
            BigInteger numerator = BigInteger.One;
            BigInteger denominator = BigInteger.Zero;

            var remainder = value;
            for (int i = 0; i < 64; i++)
            {
                var whole = BigInteger.Divide(remainder.Numerator, remainder.Denominator);
                if (remainder.Sign < 0 && !remainder.IsInteger)
                {
                    // round down, not towards zero
                    whole -= 1;
                }

                var nextNumerator = whole * numerator + previousNumerator;
                var nextDenominator = whole * denominator + previousDenominator;
                previousNumerator = numerator;
                previousDenominator = denominator;
                numerator = nextNumerator;
                denominator = nextDenominator;

                var convergent = new Rational(numerator, denominator);
                var difference = value.Subtract(convergent).Abs();
                if (difference.Sign == 0)
                {
                    return null;
                }

                if (difference.CompareTo(tolerance) < 0)
                {
                    return convergent.IsInteger ? null : convergent;
                }

                var fractionalPart = remainder.Subtract(new Rational(whole));
                if (fractionalPart.Sign == 0)
                {
                    return null;
                }

                remainder = new Rational(fractionalPart.Denominator, fractionalPart.Numerator);
            }

            return null;
        }

        private static string ToMixedNumber(Rational value)
        {
            var absolute = BigInteger.Abs(value.Numerator);
            var whole = BigInteger.Divide(absolute, value.Denominator);
            var rest = BigInteger.Remainder(absolute, value.Denominator);
            return (value.Sign < 0 ? "-" : "") + whole.ToString(CultureInfo.InvariantCulture) + ToUnicode(rest, value.Denominator);
        }

        private static string ToUnicode(Rational value)
        {
            return (value.Sign < 0 ? "-" : "") + ToUnicode(BigInteger.Abs(value.Numerator), value.Denominator);
        }

        /// <summary>
        /// Writes a fraction of two non-negative integers: the character ⅛ if there is one for the
        /// fraction, and superscript digits, U+2044 FRACTION SLASH and subscript digits otherwise.
        /// </summary>
        public static string ToUnicode(BigInteger numerator, BigInteger denominator)
        {
            if (numerator < 10 && denominator <= 10 &&
                singleCharacters.TryGetValue(((int)numerator, (int)denominator), out var character))
            {
                return character;
            }

            var sb = new StringBuilder();
            foreach (char digit in numerator.ToString(CultureInfo.InvariantCulture))
            {
                sb.Append(Superscripts[digit - '0']);
            }

            sb.Append(FractionSlash);

            foreach (char digit in denominator.ToString(CultureInfo.InvariantCulture))
            {
                sb.Append(Subscripts[digit - '0']);
            }

            return sb.ToString();
        }
    }
}
