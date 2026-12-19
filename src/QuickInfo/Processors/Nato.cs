using System;
using System.Collections.Generic;
using System.Linq;
using static QuickInfo.NodeFactory;

namespace QuickInfo
{
    /// <summary>
    /// Spells a text with the NATO phonetic alphabet: "nato kirill" is Kilo India Romeo India Lima Lima.
    /// </summary>
    [Processor("NATO alphabet", Order = 10)]
    public class Nato : IProcessor
    {
        private static readonly string[] letters =
        {
            "Alfa", "Bravo", "Charlie", "Delta", "Echo", "Foxtrot", "Golf", "Hotel", "India",
            "Juliett", "Kilo", "Lima", "Mike", "November", "Oscar", "Papa", "Quebec", "Romeo",
            "Sierra", "Tango", "Uniform", "Victor", "Whiskey", "X-ray", "Yankee", "Zulu"
        };

        private static readonly string[] digits =
        {
            "Zero", "One", "Two", "Three", "Four", "Five", "Six", "Seven", "Eight", "Nine"
        };

        private static readonly HashSet<string> tableTriggers = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "nato",
            "nato alphabet",
            "phonetic alphabet",
            "nato phonetic alphabet"
        };

        public object GetResult(Query query)
        {
            if (query.IsHelp)
            {
                return HelpTable(
                    ("nato quick", "Spell with the NATO phonetic alphabet"),
                    ("nato", "NATO phonetic alphabet"));
            }

            var input = query.OriginalInputTrim;
            if (tableTriggers.Contains(input))
            {
                var rows = letters.Select(word => (word.Substring(0, 1), word))
                    .Concat(digits.Select((word, digit) => (digit.ToString(), word)));
                return NameValueTable(entries: rows.ToArray());
            }

            const string prefix = "nato ";
            if (input.Length > prefix.Length &&
                input.Length <= 200 &&
                input.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                return Answer(Spell(input.Substring(prefix.Length).Trim()));
            }

            return null;
        }

        /// <summary>
        /// Replaces each letter A to Z and each digit with its word. The words of a word of the
        /// text are separated by spaces, and the words of the text by " / ".
        /// </summary>
        public static string Spell(string text)
        {
            var words = new List<string>();
            foreach (var word in text.SplitIntoWords())
            {
                var parts = new List<string>();
                foreach (char c in word)
                {
                    char upper = char.ToUpperInvariant(c);
                    if (upper >= 'A' && upper <= 'Z')
                    {
                        parts.Add(letters[upper - 'A']);
                    }
                    else if (c >= '0' && c <= '9')
                    {
                        parts.Add(digits[c - '0']);
                    }
                    else
                    {
                        parts.Add(c.ToString());
                    }
                }

                words.Add(string.Join(" ", parts));
            }

            return string.Join(" / ", words);
        }
    }
}
