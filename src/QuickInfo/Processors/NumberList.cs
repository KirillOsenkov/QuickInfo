using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using static QuickInfo.NodeFactory;

namespace QuickInfo
{
    [Processor("Numbers", Order = 20)]
    public class NumberList : IProcessor
    {
        public object GetResult(Query query)
        {
            if (query.IsHelp)
            {
                return HelpTable(
                    ("16000 41500 3000 2500 12000", "Quick sum of several numbers"),
                    ("3 19 4 -2 7 7 1", "Sum, average, product, sort, min, max"),
                    ("9,1,100,42,0,0,19", "Comma or space delimited sequences"));
            }

            var list = query.TryGetStructure<SeparatedList>();
            if (list != null)
            {
                var numbersList = list.GetStructuresOfType<Double>();
                if (numbersList != null && numbersList.Count == list.Count)
                {
                    return GetResult(list, numbersList);
                }
            }

            return null;
        }

        private object GetResult(SeparatedList originalList, IReadOnlyList<Double> numbersList)
        {
            var list = numbersList.Select(l => l.Value).ToList();

            var integerList = originalList.GetStructuresOfType<Integer>();
            bool allIntegers = integerList.Count == originalList.Count;

            // The digits of each number read as hex, or null if one of them is not a hex number that fits in an int.
            List<int> hexValues = null;
            if (allIntegers)
            {
                hexValues = new List<int>();
                foreach (var integer in integerList)
                {
                    if (!integer.TryForceHexadecimalValue(out int hexValue))
                    {
                        hexValues = null;
                        break;
                    }

                    hexValues.Add(hexValue);
                }
            }

            // "F0 9F 8D 92" is a list of hex numbers, although "92" alone is read as a decimal number.
            // "1e3" alone is a number in scientific notation and does not make the list a hex list.
            bool isHexList = hexValues != null && originalList.Parts.Any(part =>
                !StructureParser.IsReadAs<Double>(part) &&
                StructureParser.TryGetStructure<Integer>(part) is Integer integer &&
                integer.Kind == IntegerKind.Hexadecimal);
            if (isHexList)
            {
                list = hexValues.Select(v => (double)v).ToList();
            }

            var pairs = new List<(string, string)>
            {
                ("Sum:", Format(list.Sum())),
                ("Product:", Format(list.Aggregate(1.0, (n, m) => n * m))),
                ("Average:", Format(list.Average())),
                ("Median:", Format(GetMedian(list))),
                ("Standard deviation:", UnitConverter.FormatNumber(GetStandardDeviation(list, isSample: false), 15)),
                ("Sample standard deviation:", list.Count > 1 ? UnitConverter.FormatNumber(GetStandardDeviation(list, isSample: true), 15) : ""),
                ("Min:", Format(list.Min())),
                ("Max:", Format(list.Max())),
                ("Count:", list.Count.ToString(CultureInfo.InvariantCulture)),
                ("Sorted:", string.Join(", ", list.OrderBy(s => s).Select(Format)))
            };

            if (allIntegers)
            {
                if (hexValues != null)
                {
                    pairs.Add(("Hex to decimal:", string.Join(", ", hexValues.Select(v => v.ToString(CultureInfo.InvariantCulture)))));
                }

                if (integerList.All(i => i.Kind == IntegerKind.Decimal))
                {
                    IEnumerable<string> hexList = null;
                    string separator = ", ";
                    if (integerList.All(i => i.Value >= 0 && i.Value < 256))
                    {
                        hexList = integerList.Select(l => l.Value.ToHex().PadLeft(2, '0'));
                        separator = " ";
                    }
                    else
                    {
                        hexList = integerList.Select(l => l.Value.ToHex());
                    }

                    pairs.Add(("Decimal to hex:", string.Join(separator, hexList)));
                }
            }

            return NameValueTable(null, right => right.Style = NodeStyles.Fixed, pairs.ToArray());
        }

        /// <summary>
        /// The middle number of the sorted numbers, or the average of the two middle numbers.
        /// </summary>
        public static double GetMedian(IReadOnlyList<double> numbers)
        {
            var sorted = numbers.OrderBy(n => n).ToArray();
            int middle = sorted.Length / 2;
            return sorted.Length % 2 == 1 ? sorted[middle] : (sorted[middle - 1] + sorted[middle]) / 2;
        }

        /// <summary>
        /// The standard deviation of the numbers. For a sample, the sum of the squares is divided
        /// by the count minus one, and for all numbers of a population by the count.
        /// </summary>
        public static double GetStandardDeviation(IReadOnlyList<double> numbers, bool isSample)
        {
            double average = numbers.Average();
            double sumOfSquares = numbers.Sum(n => (n - average) * (n - average));
            return System.Math.Sqrt(sumOfSquares / (isSample ? numbers.Count - 1 : numbers.Count));
        }

        private static string Format(double value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }
    }
}
