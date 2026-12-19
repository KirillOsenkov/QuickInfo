namespace QuickInfo
{
    /// <summary>
    /// Conversions between sRGB colors and the color notations of CSS.
    /// A red, green or blue value is a number from 0 to 255.
    /// </summary>
    public static class ColorSpaces
    {
        /// <summary>
        /// Hue in degrees from 0 to 360, saturation and lightness from 0 to 1.
        /// </summary>
        public static (double h, double s, double l) RgbToHsl(int red, int green, int blue)
        {
            double r = red / 255.0;
            double g = green / 255.0;
            double b = blue / 255.0;
            double max = System.Math.Max(r, System.Math.Max(g, b));
            double min = System.Math.Min(r, System.Math.Min(g, b));
            double l = (max + min) / 2;
            double chroma = max - min;
            if (chroma == 0)
            {
                return (0, 0, l);
            }

            double s = chroma / (1 - System.Math.Abs(2 * l - 1));
            return (GetHue(r, g, b, max, chroma), s, l);
        }

        public static (int r, int g, int b) HslToRgb(double h, double s, double l)
        {
            double chroma = (1 - System.Math.Abs(2 * l - 1)) * s;
            return FromHueAndChroma(h, chroma, l - chroma / 2);
        }

        /// <summary>
        /// Hue in degrees from 0 to 360, saturation and value from 0 to 1.
        /// </summary>
        public static (double h, double s, double v) RgbToHsv(int red, int green, int blue)
        {
            double r = red / 255.0;
            double g = green / 255.0;
            double b = blue / 255.0;
            double max = System.Math.Max(r, System.Math.Max(g, b));
            double min = System.Math.Min(r, System.Math.Min(g, b));
            double chroma = max - min;
            if (chroma == 0)
            {
                return (0, 0, max);
            }

            return (GetHue(r, g, b, max, chroma), chroma / max, max);
        }

        public static (int r, int g, int b) HsvToRgb(double h, double s, double v)
        {
            double chroma = v * s;
            return FromHueAndChroma(h, chroma, v - chroma);
        }

        /// <summary>
        /// Cyan, magenta, yellow and black from 0 to 1, without a color profile.
        /// </summary>
        public static (double c, double m, double y, double k) RgbToCmyk(int red, int green, int blue)
        {
            double r = red / 255.0;
            double g = green / 255.0;
            double b = blue / 255.0;
            double k = 1 - System.Math.Max(r, System.Math.Max(g, b));
            if (k >= 1)
            {
                return (0, 0, 0, 1);
            }

            return ((1 - r - k) / (1 - k), (1 - g - k) / (1 - k), (1 - b - k) / (1 - k), k);
        }

        public static (int r, int g, int b) CmykToRgb(double c, double m, double y, double k)
        {
            return (ToByte((1 - c) * (1 - k)), ToByte((1 - m) * (1 - k)), ToByte((1 - y) * (1 - k)));
        }

        /// <summary>
        /// The OKLCH color of CSS: lightness from 0 to 1, chroma from 0 to about 0.4, hue in degrees.
        /// See https://bottosson.github.io/posts/oklab/.
        /// </summary>
        public static (double l, double c, double h) RgbToOklch(int red, int green, int blue)
        {
            double r = ToLinear(red / 255.0);
            double g = ToLinear(green / 255.0);
            double b = ToLinear(blue / 255.0);

            double l = CubeRoot(0.4122214708 * r + 0.5363325363 * g + 0.0514459929 * b);
            double m = CubeRoot(0.2119034982 * r + 0.6806995451 * g + 0.1073969566 * b);
            double s = CubeRoot(0.0883024619 * r + 0.2817188376 * g + 0.6299787005 * b);

            double lightness = 0.2104542553 * l + 0.7936177850 * m - 0.0040720468 * s;
            double a = 1.9779984951 * l - 2.4285922050 * m + 0.4505937099 * s;
            double b2 = 0.0259040371 * l + 0.7827717662 * m - 0.8086757660 * s;

            double chroma = System.Math.Sqrt(a * a + b2 * b2);
            if (chroma < 0.000001)
            {
                // A gray has no hue. Its calculated chroma is not exactly 0, because the numbers
                // of the conversion have 10 digits.
                return (lightness, 0, 0);
            }

            double hue = System.Math.Atan2(b2, a) * 180 / System.Math.PI;
            if (hue < 0)
            {
                hue += 360;
            }

            return (lightness, chroma, hue);
        }

        /// <summary>
        /// A color that sRGB does not have is converted to the nearest value of each of red, green and blue.
        /// </summary>
        public static (int r, int g, int b) OklchToRgb(double lightness, double chroma, double hue)
        {
            double radians = hue * System.Math.PI / 180;
            double a = chroma * System.Math.Cos(radians);
            double b2 = chroma * System.Math.Sin(radians);

            double l = lightness + 0.3963377774 * a + 0.2158037573 * b2;
            double m = lightness - 0.1055613458 * a - 0.0638541728 * b2;
            double s = lightness - 0.0894841775 * a - 1.2914855480 * b2;
            l = l * l * l;
            m = m * m * m;
            s = s * s * s;

            double r = 4.0767416621 * l - 3.3077115913 * m + 0.2309699292 * s;
            double g = -1.2684380046 * l + 2.6097574011 * m - 0.3413193965 * s;
            double b = -0.0041960863 * l - 0.7034186147 * m + 1.7076147010 * s;

            return (ToByte(FromLinear(r)), ToByte(FromLinear(g)), ToByte(FromLinear(b)));
        }

        /// <summary>
        /// The relative luminance of WCAG 2, from 0 for black to 1 for white.
        /// See https://www.w3.org/TR/WCAG22/#dfn-relative-luminance.
        /// </summary>
        public static double GetRelativeLuminance(int red, int green, int blue)
        {
            return 0.2126 * ToLinear(red / 255.0) + 0.7152 * ToLinear(green / 255.0) + 0.0722 * ToLinear(blue / 255.0);
        }

        /// <summary>
        /// The contrast ratio of WCAG 2, from 1 for two equal colors to 21 for black and white.
        /// </summary>
        public static double GetContrastRatio((int r, int g, int b) first, (int r, int g, int b) second)
        {
            double luminance1 = GetRelativeLuminance(first.r, first.g, first.b);
            double luminance2 = GetRelativeLuminance(second.r, second.g, second.b);
            double lighter = System.Math.Max(luminance1, luminance2);
            double darker = System.Math.Min(luminance1, luminance2);
            return (lighter + 0.05) / (darker + 0.05);
        }

        private static double GetHue(double r, double g, double b, double max, double chroma)
        {
            double hue;
            if (max == r)
            {
                hue = (g - b) / chroma % 6;
            }
            else if (max == g)
            {
                hue = (b - r) / chroma + 2;
            }
            else
            {
                hue = (r - g) / chroma + 4;
            }

            hue *= 60;
            if (hue < 0)
            {
                hue += 360;
            }

            return hue;
        }

        private static (int r, int g, int b) FromHueAndChroma(double hue, double chroma, double offset)
        {
            hue = hue % 360;
            if (hue < 0)
            {
                hue += 360;
            }

            double sector = hue / 60;
            double x = chroma * (1 - System.Math.Abs(sector % 2 - 1));
            double r = 0;
            double g = 0;
            double b = 0;
            switch ((int)sector)
            {
                case 0:
                    r = chroma;
                    g = x;
                    break;
                case 1:
                    r = x;
                    g = chroma;
                    break;
                case 2:
                    g = chroma;
                    b = x;
                    break;
                case 3:
                    g = x;
                    b = chroma;
                    break;
                case 4:
                    r = x;
                    b = chroma;
                    break;
                default:
                    r = chroma;
                    b = x;
                    break;
            }

            return (ToByte(r + offset), ToByte(g + offset), ToByte(b + offset));
        }

        // the transfer function of sRGB, see https://en.wikipedia.org/wiki/SRGB
        private static double ToLinear(double value)
        {
            return value <= 0.04045 ? value / 12.92 : System.Math.Pow((value + 0.055) / 1.055, 2.4);
        }

        private static double FromLinear(double value)
        {
            return value <= 0.0031308 ? value * 12.92 : 1.055 * System.Math.Pow(value, 1 / 2.4) - 0.055;
        }

        private static double CubeRoot(double value)
        {
            return value < 0 ? -System.Math.Pow(-value, 1.0 / 3) : System.Math.Pow(value, 1.0 / 3);
        }

        private static int ToByte(double value)
        {
            if (double.IsNaN(value) || value <= 0)
            {
                return 0;
            }

            if (value >= 1)
            {
                return 255;
            }

            return (int)System.Math.Round(value * 255);
        }
    }
}
