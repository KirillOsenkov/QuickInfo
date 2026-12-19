using System;

namespace QuickInfo
{
    public class Conversion
    {
        public Unit From { get; set; }
        public Unit To { get; set; }
        public Func<double, double> Converter { get; set; }
        public string Format { get; set; }

        /// <summary>
        /// False for a conversion that is displayed only when its target unit is asked for:
        /// "60 mph" does not display miles per second, and "60 mph in mi/s" does.
        /// </summary>
        public bool IsListed { get; set; } = true;

        public Conversion(Unit from, Unit to, Func<double, double> converter, string format)
        {
            From = from;
            To = to;
            Converter = converter;
            Format = format;
        }

        public Conversion(Unit from, Unit to, Func<double, double> converter) : this(from, to, converter, String.Empty)
        {
        }
    }
}
