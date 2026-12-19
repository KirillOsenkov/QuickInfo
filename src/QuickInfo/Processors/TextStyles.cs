using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using static QuickInfo.NodeFactory;

namespace QuickInfo
{
    /// <summary>
    /// Writes a text with the styled letters and digits of Unicode: "fancy BOSS" is 𝐁𝐎𝐒𝐒, 𝔹𝕆𝕊𝕊, ⒷⓄⓈⓈ and so on.
    /// "zalgo BOSS" adds combining marks above and below each letter.
    /// </summary>
    [Processor("Text styles", Order = 10)]
    public class TextStyles : IProcessor
    {
        private const int MaxLength = 100;

        /// <summary>
        /// A style whose letters are consecutive code points. A code point of 0 means that the
        /// style has no such characters. The exceptions are letters that were in Unicode before
        /// the style was added, at another code point: the italic h is U+210E PLANCK CONSTANT.
        /// </summary>
        private sealed class Alphabet
        {
            public string Name;
            public int UpperA;
            public int LowerA;
            public int Zero;
            public Dictionary<char, int> Exceptions;
        }

        private static readonly Alphabet[] alphabets =
        {
            new Alphabet { Name = "Bold", UpperA = 0x1D400, LowerA = 0x1D41A, Zero = 0x1D7CE },
            new Alphabet { Name = "Italic", UpperA = 0x1D434, LowerA = 0x1D44E, Exceptions = new Dictionary<char, int> { ['h'] = 0x210E } },
            new Alphabet { Name = "Bold italic", UpperA = 0x1D468, LowerA = 0x1D482 },
            new Alphabet
            {
                Name = "Script", UpperA = 0x1D49C, LowerA = 0x1D4B6,
                Exceptions = new Dictionary<char, int>
                {
                    ['B'] = 0x212C, ['E'] = 0x2130, ['F'] = 0x2131, ['H'] = 0x210B, ['I'] = 0x2110, ['L'] = 0x2112,
                    ['M'] = 0x2133, ['R'] = 0x211B, ['e'] = 0x212F, ['g'] = 0x210A, ['o'] = 0x2134
                }
            },
            new Alphabet { Name = "Bold script", UpperA = 0x1D4D0, LowerA = 0x1D4EA },
            new Alphabet
            {
                Name = "Fraktur", UpperA = 0x1D504, LowerA = 0x1D51E,
                Exceptions = new Dictionary<char, int> { ['C'] = 0x212D, ['H'] = 0x210C, ['I'] = 0x2111, ['R'] = 0x211C, ['Z'] = 0x2128 }
            },
            new Alphabet { Name = "Bold fraktur", UpperA = 0x1D56C, LowerA = 0x1D586 },
            new Alphabet
            {
                Name = "Double-struck", UpperA = 0x1D538, LowerA = 0x1D552, Zero = 0x1D7D8,
                Exceptions = new Dictionary<char, int>
                {
                    ['C'] = 0x2102, ['H'] = 0x210D, ['N'] = 0x2115, ['P'] = 0x2119, ['Q'] = 0x211A, ['R'] = 0x211D, ['Z'] = 0x2124
                }
            },
            new Alphabet { Name = "Sans-serif", UpperA = 0x1D5A0, LowerA = 0x1D5BA, Zero = 0x1D7E2 },
            new Alphabet { Name = "Sans-serif bold", UpperA = 0x1D5D4, LowerA = 0x1D5EE, Zero = 0x1D7EC },
            new Alphabet { Name = "Sans-serif italic", UpperA = 0x1D608, LowerA = 0x1D622 },
            new Alphabet { Name = "Sans-serif bold italic", UpperA = 0x1D63C, LowerA = 0x1D656 },
            new Alphabet { Name = "Monospace", UpperA = 0x1D670, LowerA = 0x1D68A, Zero = 0x1D7F6 },
            new Alphabet
            {
                Name = "Circled", UpperA = 0x24B6, LowerA = 0x24D0, Zero = 0x245F,
                Exceptions = new Dictionary<char, int> { ['0'] = 0x24EA }
            },
            new Alphabet
            {
                Name = "Negative circled", UpperA = 0x1F150, LowerA = 0x1F150, Zero = 0x2775,
                Exceptions = new Dictionary<char, int> { ['0'] = 0x24FF }
            },
            new Alphabet { Name = "Squared", UpperA = 0x1F130, LowerA = 0x1F130 },
            new Alphabet { Name = "Negative squared", UpperA = 0x1F170, LowerA = 0x1F170 },
            new Alphabet { Name = "Parenthesized", UpperA = 0x1F110, LowerA = 0x249C, Zero = 0x2473, Exceptions = new Dictionary<char, int> { ['0'] = '0' } },
            new Alphabet { Name = "Fullwidth", UpperA = 0xFF21, LowerA = 0xFF41, Zero = 0xFF10 },
        };

        private const string SmallCaps = "ᴀʙᴄᴅᴇꜰɢʜɪᴊᴋʟᴍɴᴏᴘǫʀꜱᴛᴜᴠᴡxʏᴢ";

        // each character and the character that looks like it turned upside down
        private static readonly Dictionary<char, char> upsideDown = CreateUpsideDownMap(
            "aɐ", "bq", "cɔ", "dp", "eǝ", "fɟ", "gƃ", "hɥ", "iᴉ", "jɾ", "kʞ", "mɯ", "nu", "rɹ", "tʇ", "vʌ", "wʍ", "yʎ",
            "A∀", "CↃ", "Dᗡ", "EƎ", "FℲ", "G⅁", "Jſ", "L⅂", "MW", "PԀ", "T⊥", "U∩", "VΛ", "Y⅄",
            "1⇂", "2ᄅ", "3Ɛ", "4ㄣ", "5ϛ", "69", "7ㄥ",
            ".˙", ",'", "?¿", "!¡", "\"„", "&⅋", "_‾", "()", "[]", "{}", "<>");

        private static Dictionary<char, char> CreateUpsideDownMap(params string[] pairs)
        {
            var map = new Dictionary<char, char>();
            foreach (var pair in pairs)
            {
                // the pair works in both directions: "b" is "q" and "q" is "b"
                if (!map.ContainsKey(pair[0]))
                {
                    map.Add(pair[0], pair[1]);
                }

                if (!map.ContainsKey(pair[1]))
                {
                    map.Add(pair[1], pair[0]);
                }
            }

            return map;
        }

        // U+0300 to U+0315 and others are displayed above a letter, U+0316 to U+0333 and others below it
        private static readonly int[] marksAbove =
        {
            0x0300, 0x0301, 0x0302, 0x0303, 0x0304, 0x0305, 0x0306, 0x0307, 0x0308, 0x0309, 0x030A, 0x030B, 0x030C,
            0x030D, 0x030E, 0x030F, 0x0310, 0x0311, 0x0312, 0x0313, 0x0314, 0x033D, 0x033E, 0x033F, 0x0342, 0x0343,
            0x0344, 0x0346, 0x034A, 0x034B, 0x034C, 0x0350, 0x0351, 0x0352, 0x0357, 0x035B, 0x0363, 0x0364, 0x0365,
            0x0366, 0x0367, 0x0368, 0x0369, 0x036A, 0x036B, 0x036C, 0x036D, 0x036E, 0x036F
        };

        private static readonly int[] marksBelow =
        {
            0x0316, 0x0317, 0x0318, 0x0319, 0x031C, 0x031D, 0x031E, 0x031F, 0x0320, 0x0323, 0x0324, 0x0325, 0x0326,
            0x0329, 0x032A, 0x032B, 0x032C, 0x032D, 0x032E, 0x032F, 0x0330, 0x0331, 0x0332, 0x0333, 0x0339, 0x033A,
            0x033B, 0x033C, 0x0345, 0x0347, 0x0348, 0x0349, 0x034D, 0x034E, 0x0353, 0x0354, 0x0355, 0x0356, 0x0359,
            0x035A
        };

        private static readonly Random random = new Random();

        public object GetResult(Query query)
        {
            if (query.IsHelp)
            {
                return HelpTable(
                    ("fancy Quick Info", "Text in Unicode styles: 𝐛𝐨𝐥𝐝, 𝕕𝕠𝕦𝕓𝕝𝕖, ⓒⓘⓡⓒⓛⓔⓓ and others"),
                    ("zalgo Quick Info", "Text with combining marks"));
            }

            var input = query.OriginalInputTrim;

            var text = GetTextAfterPrefix(input, "fancy ");
            if (text != null)
            {
                var rows = GetStyles(text);
                rows.Add(("Zalgo", Zalgo(text)));
                return NameValueTable(entries: rows.Select(r => (r.name + ":", r.text)).ToArray());
            }

            text = GetTextAfterPrefix(input, "zalgo ");
            if (text != null)
            {
                return Answer(Zalgo(text));
            }

            return null;
        }

        private static string GetTextAfterPrefix(string input, string prefix)
        {
            if (input.Length > prefix.Length &&
                input.Length <= prefix.Length + MaxLength &&
                input.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                var text = input.Substring(prefix.Length).Trim();
                return text.Length > 0 ? text : null;
            }

            return null;
        }

        /// <summary>
        /// Returns the text in each style. A character that a style does not have is left as it is.
        /// </summary>
        public static List<(string name, string text)> GetStyles(string text)
        {
            var result = new List<(string, string)>();

            foreach (var alphabet in alphabets)
            {
                var sb = new StringBuilder();
                foreach (char c in text)
                {
                    int codePoint = Convert(alphabet, c);
                    if (codePoint == c)
                    {
                        sb.Append(c);
                    }
                    else
                    {
                        sb.Append(char.ConvertFromUtf32(codePoint));
                    }
                }

                result.Add((alphabet.Name, sb.ToString()));
            }

            result.Add(("Small capitals", new string(text.Select(c => c >= 'a' && c <= 'z' ? SmallCaps[c - 'a'] : c).ToArray())));
            result.Add(("Upside down", new string(text.Reverse().Select(c => upsideDown.TryGetValue(c, out var turned) ? turned : c).ToArray())));
            result.Add(("Strikethrough", AddMark(text, '\u0336')));
            result.Add(("Underline", AddMark(text, '\u0332')));

            return result;
        }

        private static int Convert(Alphabet alphabet, char c)
        {
            if (alphabet.Exceptions != null && alphabet.Exceptions.TryGetValue(c, out int exception))
            {
                return exception;
            }

            if (c >= 'A' && c <= 'Z' && alphabet.UpperA != 0)
            {
                return alphabet.UpperA + (c - 'A');
            }

            if (c >= 'a' && c <= 'z' && alphabet.LowerA != 0)
            {
                return alphabet.LowerA + (c - 'a');
            }

            if (c >= '0' && c <= '9' && alphabet.Zero != 0)
            {
                return alphabet.Zero + (c - '0');
            }

            if (alphabet.Name == "Fullwidth")
            {
                if (c == ' ')
                {
                    return 0x3000;
                }

                if (c > ' ' && c < 0x7F)
                {
                    return 0xFF00 + (c - 0x20);
                }
            }

            return c;
        }

        private static string AddMark(string text, char mark)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < text.Length; i++)
            {
                sb.Append(text[i]);

                // after the second half of a character that is two chars long, not between the halves
                if (!char.IsHighSurrogate(text[i]) && !char.IsWhiteSpace(text[i]))
                {
                    sb.Append(mark);
                }
            }

            return sb.ToString();
        }

        /// <summary>
        /// Adds random combining marks above and below each letter and digit.
        /// </summary>
        public static string Zalgo(string text)
        {
            var sb = new StringBuilder();
            lock (random)
            {
                for (int i = 0; i < text.Length; i++)
                {
                    sb.Append(text[i]);
                    if (char.IsHighSurrogate(text[i]) || char.IsWhiteSpace(text[i]))
                    {
                        continue;
                    }

                    int above = random.Next(2, 6);
                    for (int j = 0; j < above; j++)
                    {
                        sb.Append((char)marksAbove[random.Next(marksAbove.Length)]);
                    }

                    int below = random.Next(2, 6);
                    for (int j = 0; j < below; j++)
                    {
                        sb.Append((char)marksBelow[random.Next(marksBelow.Length)]);
                    }
                }
            }

            return sb.ToString();
        }
    }
}
