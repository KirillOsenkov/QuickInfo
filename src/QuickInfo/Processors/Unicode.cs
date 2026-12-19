using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using static QuickInfo.NodeFactory;
using static System.StringComparison;

namespace QuickInfo
{
    [Processor("Unicode", Order = 50)]
    public class Unicode : IProcessor
    {
        const int MaxSymbolsToReturn = 100;

        private Dictionary<int, string> descriptions = new Dictionary<int, string>();
        private (string, int)[] index;
        private IReadOnlyList<UnicodeBlock> blocks;

        public Unicode()
        {
            BuildUnicodeList();
        }

        public object GetResult(Query query)
        {
            if (query.IsHelp)
            {
                return HelpTable(
                    ("unicode", "Display all Unicode blocks"),
                    ("cherries", "Lookup a unicode char/emoji"),
                    ("\\U0001F352", "Lookup char"),
                    ("\\U0001F347 \\U0001F352", "Lookup multiple chars"),
                    ("🍒", "Show char info"),
                    ("F0 9F 8D 92 F0 9F 8D 87", "Decode from UTF-8 bytes"),
                    ("utf8 пример", "Encode in UTF-8"));
            }

            var input = query.OriginalInput;

            // These queries have an answer of another processor, and they are also the start of a
            // word of a character name: "guid" would display U+1F9AE GUIDE DOG below the new GUID.
            if (string.Equals(input.Trim(), "color", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(input.Trim(), "guid", StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            if (input.Length == 1)
            {
                return GetResult(input[0], useCard: false);
            }

            if (input.Length == 2 && char.IsHighSurrogate(input[0]) && char.IsLowSurrogate(input[1]))
            {
                return GetResult(char.ConvertToUtf32(input[0], input[1]), useCard: false);
            }

            // Every block name starts with the empty text, so an empty query is the name of no block.
            if (string.IsNullOrWhiteSpace(input))
            {
                return null;
            }

            // An emoji of several code points, or another short text of symbols:
            // the text itself, and each of its code points.
            var symbols = input.Trim();
            if (IsSymbolSequence(symbols))
            {
                var sample = Answer(symbols);
                sample.Style = NodeStyles.CharSample;
                return new List<object> { sample, GetResult(symbols) };
            }

            if (string.Equals(input, "Unicode", StringComparison.OrdinalIgnoreCase))
            {
                return HorizontalList(blocks.Select(b => SearchLink(b.Name)).ToArray());
            }

            var prefix = query.TryGetStructure<Prefix>();
            if (prefix != null)
            {
                if (prefix.PrefixKind == "utf8 ")
                {
                    return GetResult(prefix.RemainderString);
                }

                if (prefix.PrefixKind == "unicode ")
                {
                    var lookup = LookupUnicodeCharacter(prefix.RemainderString);
                    if (lookup != null)
                    {
                        return lookup;
                    }
                }

                if (prefix.PrefixKind == "U+")
                {
                    var integer = StructureParser.TryGetStructure<Integer>(prefix.Remainder);
                    if (integer != null && integer.TryForceHexadecimalValue(out int hexValue) && IsUnicodeCodepoint(hexValue))
                    {
                        return GetResult(hexValue, useCard: false);
                    }
                }
            }

            var bytes = query.TryGetStructure<byte[]>();
            if (bytes != null)
            {
                return GetResult(bytes);
            }

            var list = query.TryGetStructure<SeparatedList>();
            if (list != null)
            {
                var sb = new StringBuilder();

                var codepoints = list.GetStructuresOfType<Prefix>();
                foreach (var uPrefix in codepoints)
                {
                    var integer = StructureParser.TryGetStructure<Integer>(uPrefix.Remainder);
                    if (integer != null && integer.TryForceHexadecimalValue(out int hexValue) && IsUnicodeCodepoint(hexValue))
                    {
                        sb.Append(char.ConvertFromUtf32(hexValue));
                    }
                }

                if (sb.Length > 0)
                {
                    return GetResult(sb.ToString());
                }
            }

            bool IsSurrogate(UnicodeBlock block) => block.Name == "High Surrogates" ||
                                                    block.Name == "Low Surrogates" ||
                                                    block.Name == "High Private Use Surrogates";

            // A block whose name is the input or starts with it has the highest precedence: "Musical" and
            // "Musical Symbols" result in the "Musical Symbols" block rather than in "Byzantine Musical Symbols",
            // and "Supple" results in "Supplemental Arrows-A" rather than in "Latin-1 Supplement".
            // Characters whose names have the words of the input are next: "eta" results in the Greek
            // letters and not in the "Tibetan" block, which only has these letters inside its name.
            // A block that has the input anywhere in its name is last. All matches are case-insensitive.
            var match = blocks.Where(b => !IsSurrogate(b) && b.Name.Equals(input, OrdinalIgnoreCase)).Concat(
                        blocks.Where(b => !IsSurrogate(b) && b.Name.StartsWith(input, OrdinalIgnoreCase)))
                .FirstOrDefault();

            if (match.Name != null) // `default(UnicodeBlock).Name` returns `null`
            {
                return ListBlock(match);
            }

            var words = input.SplitIntoWords();
            var positions = SortedSearch.FindItems(index, words, t => t.Item1, t => t.Item2);
            if (positions.Any())
            {
                bool useCard = positions.Count() > 1;
                var upperCaseWords = words.Select(w => w.ToUpperInvariant()).ToArray();

                // Names that have each word of the input as a whole word are first,
                // then the names that have words that start with the words of the input.
                var characters = positions
                    .OrderBy(i => HasWholeWords(descriptions[i], upperCaseWords) ? 0 : 1)
                    .ThenBy(i => i)
                    .Take(MaxSymbolsToReturn)
                    .Select(i => GetResult(i, useCard))
                    .ToArray();

                return HorizontalList(characters);
            }

            match = blocks.Where(b => !IsSurrogate(b) && b.Name.IndexOf(input, OrdinalIgnoreCase) != -1).FirstOrDefault();
            if (match.Name != null)
            {
                return ListBlock(match);
            }

            return null;
        }

        /// <summary>
        /// True if each of the words is a whole word of the name. The name and the words are in upper case.
        /// </summary>
        private static bool HasWholeWords(string name, string[] words)
        {
            foreach (var word in words)
            {
                if (!HasWholeWord(name, word))
                {
                    return false;
                }
            }

            return true;
        }

        private static bool HasWholeWord(string name, string word)
        {
            int start = name.IndexOf(word, Ordinal);
            while (start != -1)
            {
                // a word is between spaces or hyphens: POINTING is a whole word of LEFT-POINTING
                int end = start + word.Length;
                if ((start == 0 || name[start - 1] == ' ' || name[start - 1] == '-') &&
                    (end == name.Length || name[end] == ' ' || name[end] == '-'))
                {
                    return true;
                }

                start = name.IndexOf(word, start + 1, Ordinal);
            }

            return false;
        }

        // The longest text of symbols whose characters are listed.
        private const int MaxSequenceLength = 16;

        /// <summary>
        /// True for a text of two or more symbols, such as an emoji that is a sequence of
        /// several code points (a person, a skin tone, a zero width joiner, a gender sign).
        /// False for a text with a letter, a digit, a space or an ASCII character.
        /// </summary>
        private static bool IsSymbolSequence(string text)
        {
            if (text.Length < 2 || text.Length > MaxSequenceLength * 2)
            {
                return false;
            }

            var codePoints = text.EnumerateCodePoints();
            if (codePoints.Length < 2 || codePoints.Length > MaxSequenceLength)
            {
                return false;
            }

            foreach (var codePoint in codePoints)
            {
                if (codePoint < 0x80)
                {
                    return false;
                }

                switch (UnicodeDatabase.GetCategory(codePoint))
                {
                    case UnicodeCategory.UppercaseLetter:
                    case UnicodeCategory.LowercaseLetter:
                    case UnicodeCategory.TitlecaseLetter:
                    case UnicodeCategory.ModifierLetter:
                    case UnicodeCategory.OtherLetter:
                    case UnicodeCategory.DecimalDigitNumber:
                    case UnicodeCategory.SpaceSeparator:
                    case UnicodeCategory.LineSeparator:
                    case UnicodeCategory.ParagraphSeparator:
                    case UnicodeCategory.Control:
                        return false;
                }
            }

            return true;
        }

        private object ListBlock(UnicodeBlock block)
        {
            var characters = HorizontalList(block.CodePoints.Select(i => GetResult(i)).ToArray());
            return characters;
        }

        private object LookupUnicodeCharacter(string input)
        {
            // naive linear lookup is about 70-80 ms
            // TODO: optimize this?
            var upperCaseInput = input.Trim().ToUpperInvariant();
            if (upperCaseInput.Length == 0)
            {
                return null;
            }

            var upperCaseWords = upperCaseInput.SplitIntoWords().ToArray();

            // The names that have the words of the input as whole words are first, then the names that
            // have a word that starts with the input, then the names that have the input anywhere.
            var hits = new List<(int rank, int codePoint)>();
            foreach (var d in descriptions)
            {
                int position = d.Value.IndexOf(upperCaseInput, Ordinal);
                if (position == -1)
                {
                    continue;
                }

                int rank = 2;
                if (HasWholeWords(d.Value, upperCaseWords))
                {
                    rank = 0;
                }
                else
                {
                    while (position != -1)
                    {
                        if (position == 0 || d.Value[position - 1] == ' ')
                        {
                            rank = 1;
                            break;
                        }

                        position = d.Value.IndexOf(upperCaseInput, position + 1, Ordinal);
                    }
                }

                hits.Add((rank, d.Key));
            }

            var resultCards = hits
                .OrderBy(h => h.rank)
                .ThenBy(h => h.codePoint)
                .Take(MaxSymbolsToReturn)
                .Select(h => GetResult(h.codePoint))
                .ToList();

            return RenderResultCards(resultCards);
        }

        private object RenderResultCards(List<object> resultCards)
        {
            if (resultCards.Count == 0)
            {
                return null;
            }

            if (resultCards.Count == 1)
            {
                return resultCards[0];
            }

            return resultCards;
        }

        private void BuildUnicodeList()
        {
            blocks = UnicodeDatabase.Blocks;

            foreach (var block in blocks)
            {
                foreach (var codepoint in block.CodePoints)
                {
                    // Surrogate, private use and unassigned code points have no name.
                    var name = UnicodeDatabase.GetName(codepoint);
                    if (name != null)
                    {
                        descriptions[codepoint] = name;
                    }
                }
            }

            index = SortedSearch.CreateIndex(descriptions.Select(kvp => (kvp.Value, kvp.Key)), GetSearchWords);
        }

        /// <summary>
        /// The words of a character name that a query can start with. A word with hyphens is found
        /// by each of its parts as well: "pointing" finds LEFT-POINTING ANGLE BRACKET.
        /// </summary>
        private static IEnumerable<string> GetSearchWords(string name)
        {
            foreach (var word in name.SplitIntoWords())
            {
                yield return word;

                int hyphen = word.IndexOf('-');
                if (hyphen == -1)
                {
                    continue;
                }

                // The first part is found by the word itself. A part that is a number or a code
                // point is not a word: "IDEOGRAPH-FACE" is the name of U+FACE and has nothing to do with faces.
                bool isCodePointName = word.StartsWith("IDEOGRAPH-", Ordinal) || word.StartsWith("CHARACTER-", Ordinal);
                if (isCodePointName)
                {
                    continue;
                }

                foreach (var part in word.Substring(hyphen + 1).Split('-'))
                {
                    if (part.Length > 1 && part.All(c => c >= 'A' && c <= 'Z'))
                    {
                        yield return part;
                    }
                }
            }
        }

        private object GetResult(byte[] bytes)
        {
            string text;
            try
            {
                text = Encoding.UTF8.GetString(bytes);
            }
            catch
            {
                return null;
            }

            if (text.IndexOf('\ufffd') != -1)
            {
                return null;
            }

            if (text.Any(c => !c.IsPrintable()))
            {
                return null;
            }

            return GetResult(text);
        }

        private bool IsUnicodeCodepoint(int number)
        {
            return number >= 0 && number <= 0x10ffff &&
                (number < 0xd800 || number > 0xdfff); // surrogate code points
        }

        private object GetResult(int value, bool useCard = true)
        {
            var result = new List<object>();

            // Compare the code point itself. A cast to char keeps only the low 16 bits,
            // and for U+1D800 these are the surrogate D800.
            bool isSurrogate = value >= 0xD800 && value <= 0xDFFF;
            string text = null;
            if (!isSurrogate)
            {
                text = GetCodePointText(value);
                var answer = Answer(text);
                answer.Style = NodeStyles.CharSample;
                result.Add(answer);
            }

            if (descriptions.TryGetValue(value, out string description))
            {
                result.Add(Answer(description));
            }

            var block = UnicodeDatabase.GetBlock(value);
            var category = UnicodeDatabase.GetCategory(value);
            var pairs = new List<(string, string)>
            {
                ("Code point:", $"{value} (U+{value:X4})"),
                ("Category:", $"{category} ({category.GetShortName()})"),
                ("Block:", block.Name ?? UnicodeDatabase.NoBlock),
                ("Escape:", GetEscapeString(value))
            };

            if (text != null)
            {
                pairs.Add(("UTF-8:", GetUtf8(text)));
            }

            var entityName = HtmlEntities.GetEntityName(value);
            if (entityName != null)
            {
                pairs.Add(("HTML:", "&" + entityName + ";"));
            }

            result.Add(NameValueTable(null, right =>
            {
                right.Style = NodeStyles.Fixed;
                if (block.Name != null && right.Text == block.Name)
                {
                    right.SearchLink = block.Name;
                }
            }, entries: pairs.ToArray()));

            if (!useCard)
            {
                return result;
            }

            return new Node
            {
                Text = value.ToString(),
                Style = NodeStyles.Card,
                List = result
            };
        }

        private static string GetCodePointText(int value)
        {
            var text = char.ConvertFromUtf32(value);
            // The category is read from UnicodeDatabase and not from char.GetUnicodeCategory,
            // because the runtime can have the data of an older Unicode version.
            if (UnicodeDatabase.GetCategory(value) is
                    UnicodeCategory.NonSpacingMark or
                    UnicodeCategory.SpacingCombiningMark or
                    UnicodeCategory.EnclosingMark)
            {
                const string DOTTED_CIRCLE = "\u25CC";
                text = DOTTED_CIRCLE + text;
            }

            return text;
        }

        private static string GetEscapeString(int value)
        {
            if (char.ConvertFromUtf32(value).Length == 2)
            {
                return "\\U" + value.ToHex().PadLeft(8, '0');
            }
            else
            {
                return "\\u" + value.ToHex().PadLeft(4, '0');
            }
        }

        private static string GetUtf8(string text)
        {
            return string.Join(" ", Encoding.UTF8.GetBytes(text).Select(b => b.ToString("X2")));
        }

        private object GetResult(string text)
        {
            if (text.Length == 2 && char.IsHighSurrogate(text[0]) && char.IsLowSurrogate(text[1]))
            {
                return GetResult(char.ConvertToUtf32(text[0], text[1]));
            }

            var codepoints = text.EnumerateCodePoints();

            return HorizontalList(codepoints.Select(c => GetResult(c)));
        }
    }
}
