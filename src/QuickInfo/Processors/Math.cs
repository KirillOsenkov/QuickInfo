using System;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using GuiLabs.MathParser;
using static QuickInfo.NodeFactory;

namespace QuickInfo
{
    [Processor("Math", Order = 10)]
    public class Math : IProcessor
    {
        private static readonly Random random = new Random();

        public static double Random(double lowerBound, double upperBound)
        {
            return lowerBound + Random() * (upperBound - lowerBound);
        }

        public static double Rnd(double lowerBound, double upperBound)
        {
            return Random(lowerBound, upperBound);
        }

        public static double Random(double upperBound)
        {
            return Random() * upperBound;
        }

        public static double Rnd(double upperBound)
        {
            return Random(upperBound);
        }

        public static double Random()
        {
            // System.Random is not thread-safe, and this instance is used by all threads.
            lock (random)
            {
                return random.NextDouble();
            }
        }

        public static double Rnd()
        {
            return Random();
        }

        static Math()
        {
            Binder.Default.RegisterStaticMethods<Math>();
        }

        public object GetResult(Query query)
        {
            if (query.IsHelp)
            {
                return HelpTable(
                    ("(2 + 3) * 4", ""),
                    ("2^64 + 1", "Integers of any size"),
                    ("1 << 20", "Shift"),
                    ("0xFF00 and 0x0FF0", "Bits: and, or, xor, not"),
                    ("20!", "Factorial"),
                    ("cos(pi / 4)", ""),
                    ("rnd", "Random number [0; 1)"),
                    ("Random(50, 100)", "Random number [50; 100)"));
            }

            // The math parser reads numbers with the culture of the thread. With the invariant
            // culture "1.5" is one and a half, whatever the culture of the process is.
            var previousCulture = CultureInfo.CurrentCulture;
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            try
            {
                return Evaluate(query);
            }
            finally
            {
                CultureInfo.CurrentCulture = previousCulture;
            }
        }

        // a date such as 2026-12-25, which is not the subtraction 2026 - 12 - 25
        private static readonly Regex isoDate = new Regex(@"(?<!\d)\d{4}-(0[1-9]|1[0-2])-(0[1-9]|[12]\d|3[01])(?!\d)", RegexOptions.Compiled);

        // The longest exact result with a decimal point that is displayed. 1/2^60 has 60 decimals,
        // and the 17 digits of a double are enough for it.
        private const int MaxExactDecimals = 30;

        /// <summary>
        /// Returns the result of an expression of numbers and operators without rounding:
        /// 2^64 is 18446744073709551616, and 0.1 + 0.2 is 0.3. Returns null for any other text,
        /// and for a result that has no finite decimal text, such as 1/3.
        /// </summary>
        public static string EvaluateExact(string input)
        {
            if (!ExactExpression.TryEvaluate(input, out var exact))
            {
                return null;
            }

            // A number alone is not calculated, except for 1e3, which is displayed as 1000.
            if (!exact.HasOperator && !exact.HasExponentNumber)
            {
                return null;
            }

            var text = exact.Value.ToDecimalString(MaxExactDecimals);

            // An integer is displayed in hex as well if the expression has a hex number, and in
            // binary if it has a binary number: "0xFF00 & 0x0FF0" is "3840 = 0xF00".
            if (text != null && exact.Value.IsInteger && exact.HasOperator)
            {
                var integer = exact.Value.Numerator;
                if (exact.HasHexNumber)
                {
                    text += " = 0x" + integer.ToHex();
                }
                else if (exact.HasBinaryNumber && integer.Sign >= 0)
                {
                    text += " = 0b" + ToBinary(integer);
                }
            }

            return text;
        }

        private static string ToBinary(System.Numerics.BigInteger value)
        {
            if (value.IsZero)
            {
                return "0";
            }

            var digits = new System.Text.StringBuilder();
            for (; !value.IsZero; value >>= 1)
            {
                digits.Insert(0, value.IsEven ? '0' : '1');
            }

            return digits.ToString();
        }

        private static object Evaluate(Query query)
        {
            if (isoDate.IsMatch(query.OriginalInputTrim))
            {
                return null;
            }

            var input = query.OriginalInputTrim;
            var exactText = EvaluateExact(input);
            if (exactText != null)
            {
                if (exactText == input)
                {
                    return null;
                }

                return FixedParagraph(exactText);
            }

            // An integer alone is not a calculation. A double has 17 digits at most,
            // and a longer integer would be displayed as another number.
            if (input.Length > 0 && input.All(c => c >= '0' && c <= '9'))
            {
                return null;
            }

            var compiler = new Compiler();
            var result = compiler.CompileExpression(query.OriginalInput);
            if (result.IsSuccess)
            {
                double output;
                try
                {
                    output = result.Expression();
                }
                catch (Exception ex)
                {
                    return FixedParagraph(ex.ToString());
                }

                // a result that is too large for a double, or that is not a number, such as 0/0
                if (double.IsNaN(output) || double.IsInfinity(output))
                {
                    return null;
                }

                // A double has 15 to 17 significant digits, and the last ones are not exact:
                // sqrt(2)^2 is 2.0000000000000004. The result is displayed with 15 digits.
                var outputText = UnitConverter.FormatNumber(output, 15);
                if (outputText == query.OriginalInputTrim)
                {
                    // tautology
                    return null;
                }

                return FixedParagraph(outputText);
            }

            return null;
        }
    }
}
