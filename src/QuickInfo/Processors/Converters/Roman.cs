using System;
using System.Globalization;
using System.Linq;
using System.Text;
using static QuickInfo.NodeFactory;

namespace QuickInfo
{
    [Processor("Roman numeral", Order = 30)]
    public class Roman : IProcessor
    {
        public object GetResult(Query query)
        {
            if (query.IsHelp)
            {
                return HelpTable
                (
                    ("MCMLXVIII", "Roman numerals")
                );
            }

            var integer = query.TryGetStructure<Integer>();
            if (integer != null &&
                integer.TryGetInt32(out int int32) &&
                integer.Kind != IntegerKind.Hexadecimal &&
                int32 > 0 &&
                int32 < 5000)
            {
                return ToRoman(int32);
            }

            var input = query.OriginalInputTrim;
            if (input.Length > 0 && input.Length < 17 && input.All(c => digits.Contains(c)))
            {
                int value = ParseRoman(input);
                if (value > 0)
                {
                    return value.ToString(CultureInfo.InvariantCulture);
                }
            }

            return null;
        }

        private static (int arabic, string roman)[] romanNumerals = new[]
        {
            (1000, "M"),
            (900, "CM"),
            (500, "D"),
            (400, "CD"),
            (100, "C"),
            (90, "XC"),
            (50, "L"),
            (40, "XL"),
            (10, "X"),
            (9, "IX"),
            (5, "V"),
            (4, "IV"),
            (1, "I")
        };

        private static char[] digits = new[] { 'I', 'V', 'X', 'L', 'C', 'D', 'M' };

        private string ToRoman(int value)
        {
            var sb = new StringBuilder();

            foreach (var tuple in romanNumerals)
            {
                while (value >= tuple.arabic)
                {
                    sb.Append(tuple.roman);
                    value -= tuple.arabic;
                }
            }

            return sb.ToString();
        }

        /// <summary>
        /// Returns the value of a Roman numeral, or 0 if the text is not a Roman numeral.
        /// </summary>
        private int ParseRoman(string roman)
        {
            if (string.IsNullOrEmpty(roman))
            {
                return 0;
            }

            int value = 0;

            foreach (var tuple in romanNumerals)
            {
                while (roman.StartsWith(tuple.roman, StringComparison.Ordinal))
                {
                    value += tuple.arabic;
                    roman = roman.Substring(tuple.roman.Length);
                }
            }

            // Letters are left when a smaller numeral is followed by a larger one, as in "IM" or "CIVIL".
            if (roman.Length > 0)
            {
                return 0;
            }

            return value;
        }
    }
}
