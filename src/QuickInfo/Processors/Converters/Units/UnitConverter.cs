using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using static QuickInfo.NodeFactory;

namespace QuickInfo
{
    [Processor("Units", Order = 10)]
    public class UnitConverter : IProcessor
    {
        public object GetResult(Query query)
        {
            if (query.IsHelp)
            {
                return new Node
                {
                    List = new List<object>
                    {
                        SectionHeader("Temperature"),
                        HelpTable
                        (
                            ("75 f", "")
                        ),
                        SectionHeader("Weight"),
                        HelpTable
                        (
                            ("167 lb", ""),
                            ("30 ounces to grams", "")
                        ),
                        SectionHeader("Distance"),
                        HelpTable
                        (
                            ("26.2 miles", ""),
                            ("900 ft in yards", "")
                        ),
                        SectionHeader("Speed"),
                        HelpTable
                        (
                            ("60 mph", ""),
                            ("10 km/s in mph", "")
                        ),
                        SectionHeader("Time"),
                        HelpTable
                        (
                            ("127 hours in days", "")
                        ),
                        SectionHeader("Volume"),
                        HelpTable
                        (
                            ("5 gallons in m3", ""),
                            ("3 tsp in tbsp", ""),
                            ("100 ml in oz", "")
                        ),
                        SectionHeader("Area"),
                        HelpTable
                        (
                            ("1670 sq.ft", ""),
                            ("10 acres in m2", "")
                        ),
                        SectionHeader("Fuel efficiency"),
                        HelpTable
                        (
                            ("29 mpg", "")
                        )
                    }
                };
            }

            var plus = query.TryGetStructure<InfixOperator>();
            if (plus != null && TryGetSum(plus, out double sum, out Unit sumUnit))
            {
                return GetResult(sum, sumUnit);
            }

            var tuple = query.TryGetStructure<Tuple<Double, Unit>>();
            if (tuple != null)
            {
                return GetResult(tuple.Item1.Value, tuple.Item2);
            }

            var list = query.TryGetStructure<SeparatedList>();
            if (list != null && list.SeparatorChar == ' ')
            {
                if (list.Count == 2 || list.Count == 4)
                {
                    var firstNumber = list.TryGetStructure<Double>(0);
                    var unit = list.TryGetStructure<Unit>(1);
                    if (firstNumber != null && unit != null)
                    {
                        if (list.Count == 2)
                        {
                            return GetResult(firstNumber.Value, unit);
                        }

                        var keyword = list.TryGetStructure<Keyword>(2);
                        var tounit = list.TryGetStructure<Unit>(3);
                        if ((keyword == "in" || keyword == "to") && tounit != null)
                        {
                            return GetResult(firstNumber.Value, unit, tounit);
                        }
                    }
                }

                if (list.Count == 3)
                {
                    var firstTuple = list.TryGetStructure<Tuple<Double, Unit>>(0);
                    var keyword = list.TryGetStructure<Keyword>(1);
                    var toUnit = list.TryGetStructure<Unit>(2);
                    if (firstTuple != null &&
                        (keyword == "in" || keyword == "to") &&
                        toUnit != null)
                    {
                        return GetResult(firstTuple.Item1.Value, firstTuple.Item2, toUnit);
                    }
                }

                if (list.Count == 2)
                {
                    var firstTuple = list.TryGetStructure<Tuple<Double, Unit>>(0);
                    var secondTuple = list.TryGetStructure<Tuple<Double, Unit>>(1);
                    if (firstTuple != null &&
                        secondTuple != null &&
                        firstTuple.Item2 == Units.Foot &&
                        secondTuple.Item2 == Units.Inch)
                    {
                        return GetResult(firstTuple.Item1.Value * 12 + secondTuple.Item1.Value, Units.Inch);
                    }

                    var secondNumber = list.TryGetStructure<Double>(1);
                    if (firstTuple != null &&
                        firstTuple.Item2 == Units.Foot &&
                        secondNumber != null)
                    {
                        return GetResult(firstTuple.Item1.Value * 12 + secondNumber.Value, Units.Inch);
                    }
                }

                if (list.Count == 3 || list.Count == 4)
                {
                    var firstNumber = list.TryGetStructure<Double>(0);
                    var unit = list.TryGetStructure<Unit>(1);
                    var secondNumber = list.TryGetStructure<Double>(2);

                    if (list.Count == 3 &&
                        firstNumber != null &&
                        unit == Units.Foot &&
                        secondNumber != null)
                    {
                        return GetResult(firstNumber.Value * 12 + secondNumber.Value, Units.Inch);
                    }

                    if (list.Count == 4 &&
                        firstNumber != null &&
                        unit == Units.Foot &&
                        secondNumber != null &&
                        list.TryGetStructure<Unit>(3) == Units.Inch)
                    {
                        return GetResult(firstNumber.Value * 12 + secondNumber.Value, Units.Inch);
                    }
                }
            }

            return null;
        }

        /// <summary>
        /// Adds values with units: "1 km + 500 m" is 1.5 km, in the unit of the first value.
        /// The units can differ if one can be converted to the other. Feet and inches are added
        /// to inches, as a height is written: 5' + 3" is 63 in.
        /// </summary>
        private static bool TryGetSum(object structure, out double sum, out Unit unit)
        {
            sum = 0;
            unit = null;

            var tuple = StructureParser.TryGetStructure<Tuple<Double, Unit>>(structure);
            if (tuple != null)
            {
                sum = tuple.Item1.Value;
                unit = tuple.Item2;
                return true;
            }

            var plus = StructureParser.TryGetStructure<InfixOperator>(structure);
            if (plus == null || plus.OperatorText != "+")
            {
                return false;
            }

            // "1 km + 500 m + 20 cm" is "1 km" and the sum "500 m + 20 cm"
            if (!TryGetSum(plus.Left, out double left, out Unit leftUnit) ||
                !TryGetSum(plus.Right, out double right, out Unit rightUnit))
            {
                return false;
            }

            if (leftUnit == Units.Foot && rightUnit == Units.Inch)
            {
                sum = left * 12 + right;
                unit = Units.Inch;
                return true;
            }

            if (leftUnit != rightUnit)
            {
                var conversion = FindConversion(rightUnit, leftUnit);
                if (conversion == null)
                {
                    return false;
                }

                right = conversion.Converter(right);
            }

            sum = left + right;
            unit = leftUnit;
            return true;
        }

        private object GetResult(double value, Unit unit, Unit toUnit)
        {
            var conversion = FindConversion(unit, toUnit);

            // "oz" is the ounce of weight. With a unit of volume on the other side
            // the fluid ounce is meant: "100 ml in oz", "8 oz in cups".
            if (conversion == null && toUnit == Units.Ounce)
            {
                conversion = FindConversion(unit, Units.FluidOunce);
            }

            if (conversion == null && unit == Units.Ounce)
            {
                conversion = FindConversion(Units.FluidOunce, toUnit);
            }

            if (conversion == null)
            {
                return null;
            }

            return new List<object> { GetResult(value, conversion) };
        }

        /// <summary>
        /// Returns the conversion from one unit to another, or null if the units measure different things.
        /// When there is no direct conversion, the shortest chain of conversions is used:
        /// teaspoons to cups are converted through milliliters.
        /// </summary>
        public static Conversion FindConversion(Unit from, Unit to)
        {
            if (from == null || to == null || from == to)
            {
                return null;
            }

            // breadth-first search: the chain that reaches each unit first is the shortest one
            var chains = new Dictionary<Unit, Conversion>();
            var queue = new Queue<Unit>();
            queue.Enqueue(from);

            while (queue.Count > 0)
            {
                var unit = queue.Dequeue();
                chains.TryGetValue(unit, out var chain);

                foreach (var step in Units.Conversions)
                {
                    if (step.From != unit || step.To == from || chains.ContainsKey(step.To))
                    {
                        continue;
                    }

                    var next = chain == null ? step : Combine(chain, step);
                    if (step.To == to)
                    {
                        return next;
                    }

                    chains.Add(step.To, next);
                    queue.Enqueue(step.To);
                }
            }

            return null;
        }

        private static Conversion Combine(Conversion first, Conversion second)
        {
            return new Conversion(first.From, second.To, v => second.Converter(first.Converter(v)), second.Format);
        }

        private object GetResult(double value, Unit unit)
        {
            var list = new List<object>();

            foreach (var conversion in Units.Conversions)
            {
                if (conversion.From == unit && conversion.IsListed)
                {
                    var result = GetResult(value, conversion);
                    if (result != null)
                    {
                        list.Add(result);
                    }
                }
            }

            if (list.Count == 0)
            {
                return null;
            }

            return new Node
            {
                List = list
            };
        }

        private object GetResult(double value, Conversion conversion)
        {
            var culture = CultureInfo.InvariantCulture;
            var converted = conversion.Converter(value);
            var convertedText = string.IsNullOrEmpty(conversion.Format)
                ? FormatNumber(converted)
                : converted.ToString(conversion.Format, culture);

            // "1 quart" and "4 quarts": the unit after the number that is displayed, which can be rounded
            double displayed = double.Parse(convertedText, NumberStyles.Float, culture);
            return FixedParagraph($"{FormatNumber(value)} {conversion.From.GetDisplayName(value)} = {convertedText} {conversion.To.GetDisplayName(displayed)}");
        }

        /// <summary>
        /// Writes a number with at most 14 significant digits. A double has 15 to 17, and the
        /// last ones are not exact after a multiplication: 63 * 0.0254 is 1.6001999999999998.
        /// </summary>
        public static string FormatNumber(double value)
        {
            return FormatNumber(value, 14);
        }

        /// <summary>
        /// Writes a number rounded to the given number of significant digits, without zeros at the end.
        /// </summary>
        public static string FormatNumber(double value, int significantDigits)
        {
            var culture = CultureInfo.InvariantCulture;
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                return value.ToString(culture);
            }

            var rounded = double.Parse(value.ToString("G" + significantDigits.ToString(culture), culture), NumberStyles.Float, culture);
            return rounded.ToString(culture);
        }
    }
}
