using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using static QuickInfo.NodeFactory;

namespace QuickInfo
{
    /// <summary>
    /// Dice ("d20", "2d6+3"), a coin ("coin"), a random integer ("random 1 100"), one of several
    /// things ("pick a b c"), a random order ("shuffle a b c") and filler text ("lorem 50").
    /// </summary>
    [Processor("Random", Order = 10)]
    public class RandomThings : IProcessor
    {
        private const RegexOptions Options = RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

        private static readonly Regex dice = new Regex(@"^(?:roll\s+)?(\d{1,3})?d(\d{1,4})(?:\s*([+-])\s*(\d{1,4}))?$", Options);
        private static readonly Regex number = new Regex(
            @"^(?:random|rand)(?: number| integer| int)?(?: between| from)?\s+(-?\d{1,15})(?:(?:\s+(?:and|to)\s+|\s*-\s*(?=\d)|\s+)(-?\d{1,15}))?$", Options);
        private static readonly Regex pick = new Regex(@"^(pick|choose|shuffle)(?: one of| from| between)?[\s:]+(.+)$", Options);
        private static readonly Regex lorem = new Regex(@"^lorem(?: ipsum)?(?:\s+(\d{1,4}))?$", Options);

        private static readonly HashSet<string> coinTriggers = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "coin",
            "coin flip",
            "coin toss",
            "flip a coin",
            "toss a coin",
            "heads or tails"
        };

        private const int MaxDice = 100;
        private const int MaxSides = 1000;
        private const int MaxWords = 1000;

        // The classic text, which starts every result, and after it its words in a random order.
        private const string LoremIpsum =
            "Lorem ipsum dolor sit amet, consectetur adipiscing elit, sed do eiusmod tempor incididunt ut labore et dolore magna aliqua. " +
            "Ut enim ad minim veniam, quis nostrud exercitation ullamco laboris nisi ut aliquip ex ea commodo consequat. " +
            "Duis aute irure dolor in reprehenderit in voluptate velit esse cillum dolore eu fugiat nulla pariatur. " +
            "Excepteur sint occaecat cupidatat non proident, sunt in culpa qui officia deserunt mollit anim id est laborum.";

        private static readonly string[] loremWords = LoremIpsum.Split(' ');
        private static readonly string[] plainWords = loremWords
            .Select(w => w.Trim(',', '.').ToLowerInvariant())
            .Distinct()
            .ToArray();

        private static readonly Random random = new Random();

        /// <summary>
        /// Returns a random number from min to max, both included.
        /// </summary>
        private static long Next(long min, long max)
        {
            // System.Random is not thread-safe, and this instance is used by all threads.
            lock (random)
            {
                return min + (long)(random.NextDouble() * (max - min + 1));
            }
        }

        public object GetResult(Query query)
        {
            if (query.IsHelp)
            {
                return HelpTable(
                    ("d20", "Roll dice: d6, 2d6, 3d8+2"),
                    ("coin", "Flip a coin"),
                    ("random 1 100", "Random integer"),
                    ("pick pizza, sushi, tacos", "One of several things"),
                    ("shuffle a b c d", "Random order"),
                    ("lorem 50", "Filler text of 50 words"));
            }

            var input = query.OriginalInputTrim;
            if (input.Length < 2 || input.Length > 1000)
            {
                return null;
            }

            if (coinTriggers.Contains(input))
            {
                return Answer(Next(0, 1) == 0 ? "Heads" : "Tails");
            }

            var match = dice.Match(input);
            if (match.Success)
            {
                return Roll(match);
            }

            match = number.Match(input);
            if (match.Success)
            {
                var culture = CultureInfo.InvariantCulture;
                long first = long.Parse(match.Groups[1].Value, culture);

                // "random 100" is a number from 1 to 100
                long second = match.Groups[2].Success ? long.Parse(match.Groups[2].Value, culture) : 1;
                long min = System.Math.Min(first, second);
                long max = System.Math.Max(first, second);
                return new object[]
                {
                    Answer(Next(min, max).ToString(culture)),
                    Label($"A random integer from {min.ToString(culture)} to {max.ToString(culture)}")
                };
            }

            match = pick.Match(input);
            if (match.Success)
            {
                // the things are separated by commas, or by spaces if there is no comma
                var text = match.Groups[2].Value;
                char separator = text.IndexOf(',') != -1 ? ',' : ' ';
                var items = text.Split(new[] { separator }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(item => item.Trim())
                    .Where(item => item.Length > 0)
                    .ToArray();
                if (items.Length < 2)
                {
                    return null;
                }

                if (match.Groups[1].Value.Equals("shuffle", StringComparison.OrdinalIgnoreCase))
                {
                    return Answer(string.Join(separator == ',' ? ", " : " ", Shuffle(items)));
                }

                return Answer(items[Next(0, items.Length - 1)]);
            }

            match = lorem.Match(input);
            if (match.Success)
            {
                int count = match.Groups[1].Success ? int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture) : loremWords.Length;
                if (count < 1 || count > MaxWords)
                {
                    return null;
                }

                return Paragraph(GetLoremIpsum(count));
            }

            return null;
        }

        private static object Roll(Match match)
        {
            var culture = CultureInfo.InvariantCulture;
            int count = match.Groups[1].Success ? int.Parse(match.Groups[1].Value, culture) : 1;
            int sides = int.Parse(match.Groups[2].Value, culture);
            if (count < 1 || count > MaxDice || sides < 2 || sides > MaxSides)
            {
                return null;
            }

            int bonus = match.Groups[4].Success ? int.Parse(match.Groups[4].Value, culture) : 0;
            if (match.Groups[3].Value == "-")
            {
                bonus = -bonus;
            }

            var rolls = new long[count];
            for (int i = 0; i < count; i++)
            {
                rolls[i] = Next(1, sides);
            }

            long total = rolls.Sum() + bonus;
            if (count == 1 && bonus == 0)
            {
                return Answer(total.ToString(culture));
            }

            // 2d6+3: 4 + 5 + 3 = 12
            var sum = string.Join(" + ", rolls.Select(r => r.ToString(culture)));
            if (bonus != 0)
            {
                sum += (bonus > 0 ? " + " : " - ") + System.Math.Abs(bonus).ToString(culture);
            }

            return new object[]
            {
                Answer(total.ToString(culture)),
                Label(sum + " = " + total.ToString(culture))
            };
        }

        private static string[] Shuffle(string[] items)
        {
            // the Fisher-Yates shuffle: each order has the same probability
            var result = (string[])items.Clone();
            for (int i = result.Length - 1; i > 0; i--)
            {
                int j = (int)Next(0, i);
                var item = result[i];
                result[i] = result[j];
                result[j] = item;
            }

            return result;
        }

        /// <summary>
        /// Returns the given number of words: the words of the classic text, and after them
        /// random words of the text in sentences of 6 to 14 words.
        /// </summary>
        public static string GetLoremIpsum(int count)
        {
            if (count <= loremWords.Length)
            {
                var text = string.Join(" ", loremWords.Take(count)).TrimEnd(',');
                return text.EndsWith(".", StringComparison.Ordinal) ? text : text + ".";
            }

            var sb = new StringBuilder(LoremIpsum);
            int remaining = count - loremWords.Length;
            while (remaining > 0)
            {
                int length = (int)System.Math.Min(remaining, Next(6, 14));
                for (int i = 0; i < length; i++)
                {
                    var word = plainWords[Next(0, plainWords.Length - 1)];
                    sb.Append(' ');
                    sb.Append(i == 0 ? char.ToUpperInvariant(word[0]) + word.Substring(1) : word);
                }

                sb.Append('.');
                remaining -= length;
            }

            return sb.ToString();
        }
    }
}
