using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using static QuickInfo.NodeFactory;

namespace QuickInfo
{
    [Processor("Hex", Order = 20)]
    public class Hex : IProcessor
    {
        public object GetResult(Query query)
        {
            if (query.IsHelp)
            {
                return HelpTable
                (
                    ("0x42a", ""),
                    ("79", "Convert decimal to hex"),
                    ("0b101010", "Binary number")
                );
            }

            var integer = query.TryGetStructure<Integer>();
            if (integer != null)
            {
                return GetResult(integer);
            }

            var separatedList = query.TryGetStructure<SeparatedList>();
            if (separatedList != null && separatedList.Count >= 2)
            {
                var number = separatedList.TryGetStructure<Integer>(0);
                if (number != null)
                {
                    var keyword1 = separatedList.TryGetStructure<Keyword>(1);
                    if (keyword1 != null)
                    {
                        if (keyword1 == "hex" && separatedList.Count == 2)
                        {
                            return GetResult(number);
                        }

                        if (separatedList.Count == 3 &&
                            (keyword1 == "in" || keyword1 == "to") &&
                            separatedList.TryGetStructure<Keyword>(2) == "hex")
                        {
                            return GetResult(number);
                        }
                    }
                }
                else
                {
                    number = separatedList.TryGetStructure<Integer>(1);
                    var keyword1 = separatedList.TryGetStructure<Keyword>(0);
                    if (number != null && keyword1 != null && keyword1 == "hex" && separatedList.Count == 2)
                    {
                        return GetResult(number);
                    }
                }
            }

            return null;
        }

        private IEnumerable<object> GetResult(Integer value)
        {
            return GetResultCore(value).ToArray();
        }

        private IEnumerable<object> GetResultCore(Integer value)
        {
            BigInteger bigInteger = value.Value;

            var culture = CultureInfo.InvariantCulture;

            if (value.Kind == IntegerKind.Hexadecimal)
            {
                // The digits as they were typed: BigInteger writes "FFFF" as "F" and "0FF" as "FF".
                string hex = value.OriginalText ?? bigInteger.ToString("X");
                if (hex.StartsWith("0x", System.StringComparison.OrdinalIgnoreCase))
                {
                    hex = hex.Substring(2);
                }

                hex = hex.ToUpperInvariant();

                yield return FixedParagraph($"0x{hex} = {bigInteger.ToString(culture)}");

                // Digits that start with 8 to F are read as a negative two's complement number.
                // Display the value of the same digits as a positive number as well.
                if (bigInteger < 0)
                {
                    string positiveHex = "0" + hex;
                    if (StringUtilities.TryParseHex(positiveHex, out BigInteger positive))
                    {
                        yield return FixedParagraph($"0x{positiveHex} = {positive.ToString(culture)}");
                    }
                }
            }
            else if (value.Kind == IntegerKind.Binary)
            {
                yield return FixedParagraph($"0b{value.OriginalText.Substring(2)} = {bigInteger.ToString(culture)}");
                yield return FixedParagraph($"{bigInteger.ToString(culture)} = 0x{bigInteger.ToHex()}");
            }
            else
            {
                yield return FixedParagraph($"{bigInteger.ToString(culture)} = 0x{bigInteger.ToHex()}");
            }
        }
    }
}
