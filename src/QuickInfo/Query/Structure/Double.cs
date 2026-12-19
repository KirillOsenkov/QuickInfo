using System.Globalization;

namespace QuickInfo
{
    public class Double : IStructureParser
    {
        public double Value { get; }

        public Double()
        {
        }

        public Double(double i)
        {
            Value = i;
        }

        public object TryParse(string query)
        {
            var trimmed = query.Trim();

            // The decimal separator is ".", whatever the culture of the process is.
            double result = 0;
            if (double.TryParse(trimmed, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out result))
            {
                return new Double(result);
            }

            return null;
        }

        public override string ToString()
        {
            return Value.ToString(CultureInfo.InvariantCulture);
        }
    }
}
