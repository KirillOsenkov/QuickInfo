using System;
using System.Globalization;
using System.Text.RegularExpressions;

namespace QuickInfo
{
    public class RandomInteger : IStructureParser
    {
        private readonly Regex _regex = new Regex(@"^(?:rnd\*(\d+)|(\d+)\*rnd)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private readonly Random _rnd = new Random();

        public object TryParse(string query)
        {
            var trimmed = query.Trim();

            var match = _regex.Match(trimmed);

            if (match.Success)
            {
                var numberGroup = !string.IsNullOrEmpty(match.Groups[1].Value) ? match.Groups[1].Value : match.Groups[2].Value;
                int number;
                if (!int.TryParse(numberGroup, NumberStyles.None, CultureInfo.InvariantCulture, out number))
                {
                    return null;
                }

                if (number > 255)
                {
                    return null;
                }

                StructureParser.MarkResultAsRandom();

                // System.Random is not thread-safe, and this instance is used by all threads.
                lock (_rnd)
                {
                    return new Integer(_rnd.Next(number + 1));
                }
            }

            return null;
        }
    }
}
