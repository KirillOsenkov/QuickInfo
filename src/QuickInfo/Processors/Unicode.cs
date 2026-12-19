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
                    ("lime", "Emoji by name or keyword: phoenix, citrus, flag ukraine"),
                    ("emoji", "Emoji groups, also emoji food-fruit, emoji lol"),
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
            var emoji = EmojiDatabase.Find(symbols);
            if (emoji != null && emoji.CodePoint != -1 && symbols.EnumerateCodePoints().Length == 1)
            {
                // one code point with spaces around it
                return GetResult(emoji.CodePoint, useCard: false);
            }

            // A keycap starts with a digit, so it is an emoji but not a text of symbols.
            if (emoji != null || IsSymbolSequence(symbols))
            {
                return GetSequenceResult(symbols, emoji);
            }

            if (string.Equals(input, "Unicode", StringComparison.OrdinalIgnoreCase))
            {
                return HorizontalList(blocks.Select(b => SearchLink(b.Name)).ToArray());
            }

            if (string.Equals(symbols, EmojiPrefix, StringComparison.OrdinalIgnoreCase))
            {
                return ListEmojiGroups();
            }

            if (symbols.StartsWith(EmojiPrefix + " ", StringComparison.OrdinalIgnoreCase))
            {
                var found = FindEmoji(symbols.Substring(EmojiPrefix.Length + 1));
                if (found != null)
                {
                    return found;
                }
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

            var hits = FindCharactersAndEmoji(input);
            if (hits.Count == 1 && hits[0].Emoji != null)
            {
                return GetSequenceResult(hits[0].Emoji.Text, hits[0].Emoji);
            }

            if (hits.Count > 0)
            {
                bool useCard = hits.Count > 1;
                var characters = hits
                    .Take(MaxSymbolsToReturn)
                    .Select(hit => hit.Emoji != null ? GetEmojiCard(hit.Emoji) : GetResult(hit.CodePoint, useCard))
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

        private const string EmojiPrefix = "emoji";

        /// <summary>
        /// A character or an emoji of several code points that was found by its name or by a keyword.
        /// </summary>
        private struct Hit
        {
            public int Rank;

            // the character, or the first code point of the emoji
            public int CodePoint;

            // null for a character, also for a character that is an emoji of one code point
            public EmojiInfo Emoji;
        }

        /// <summary>
        /// Finds the characters whose names have the words of the input, and the emoji that have them
        /// in their names or keywords. The order is: the name that is the input; the names that have
        /// each word of the input as a whole word; the emoji that have each word as a whole keyword;
        /// the names that have words that start with the words of the input; and then the emoji that
        /// have such words in their keywords or in the name of their group.
        /// </summary>
        private List<Hit> FindCharactersAndEmoji(string input)
        {
            var hits = new Dictionary<string, Hit>(StringComparer.Ordinal);

            var words = input.SplitIntoWords();
            var upperCaseWords = words.Select(w => w.ToUpperInvariant()).ToArray();
            var upperCaseInput = string.Join(" ", upperCaseWords);
            foreach (int codePoint in SortedSearch.FindItems(index, words, t => t.Item1, t => t.Item2))
            {
                var name = descriptions[codePoint];
                hits[char.ConvertFromUtf32(codePoint)] = new Hit
                {
                    Rank = name == upperCaseInput ? EmojiMatch.Name :
                        HasWholeWords(name, upperCaseWords) ? EmojiMatch.WordsOfName :
                        EmojiMatch.StartOfWordsOfName,
                    CodePoint = codePoint
                };
            }

            foreach (var match in EmojiDatabase.Search(input))
            {
                var emoji = match.Emoji;
                if (emoji.CodePoint == -1)
                {
                    hits[emoji.Text] = new Hit { Rank = match.Rank, CodePoint = emoji.CodePoints[0], Emoji = emoji };
                    continue;
                }

                // An emoji of one code point is displayed as the character. U+2764 HEAVY BLACK HEART
                // is found by "heart" as a character and by "red" as the emoji "red heart".
                var key = char.ConvertFromUtf32(emoji.CodePoint);
                if (!hits.TryGetValue(key, out var hit) || match.Rank < hit.Rank)
                {
                    hits[key] = new Hit { Rank = match.Rank, CodePoint = emoji.CodePoint };
                }
            }

            return hits.Values
                .OrderBy(hit => hit.Rank)
                .ThenBy(hit => hit.CodePoint)
                .ThenBy(hit => hit.Emoji == null ? -1 : hit.Emoji.Order)
                .ToList();
        }

        /// <summary>
        /// The emoji of a group or of a subgroup ("emoji food-fruit"), or the emoji that are
        /// found by their names and keywords ("emoji lol"). Characters that are not emoji are left out.
        /// </summary>
        private object FindEmoji(string text)
        {
            // The skin tones of the people of a group are left out: there are five or more for each person.
            var group = EmojiDatabase.FindGroup(text);
            var found = group != null
                ? group.Where(e => !e.HasSkinTone).ToArray()
                : EmojiDatabase.Search(text).Select(m => m.Emoji).Take(MaxSymbolsToReturn).ToArray();
            if (found.Length == 0)
            {
                return null;
            }

            if (found.Length == 1)
            {
                var emoji = found[0];
                return emoji.CodePoint != -1 ? GetResult(emoji.CodePoint, useCard: false) : GetSequenceResult(emoji.Text, emoji);
            }

            return HorizontalList(found.Select(e => e.CodePoint != -1 ? GetResult(e.CodePoint) : GetEmojiCard(e)).ToArray());
        }

        /// <summary>
        /// The groups of emoji, each with its subgroups. A click on a name lists the emoji.
        /// </summary>
        private static object ListEmojiGroups()
        {
            var rows = new List<object>();
            foreach (var group in EmojiDatabase.Groups)
            {
                var subgroups = new List<object>();
                foreach (var subgroup in group.Subgroups)
                {
                    if (subgroups.Count > 0)
                    {
                        subgroups.Add(Label(" "));
                    }

                    subgroups.Add(new Node { Text = subgroup, SearchLink = EmojiPrefix + " " + subgroup });
                }

                rows.Add(new Node
                {
                    Kind = NodeKinds.Row,
                    List = new object[]
                    {
                        new Node { Kind = NodeKinds.Cell, Text = group.Name, SearchLink = EmojiPrefix + " " + group.Name },
                        new Node { Kind = NodeKinds.Cell, List = subgroups }
                    }
                });
            }

            int count = EmojiDatabase.All.Count(e => !e.HasSkinTone && !e.IsComponent);
            return new List<object>
            {
                Answer($"Emoji {EmojiDatabase.Version}"),
                Label($"{count.ToString("N0", CultureInfo.InvariantCulture)} emoji in {EmojiDatabase.Groups.Count} groups, and their skin tones"),
                new Node { Kind = NodeKinds.Table, List = rows }
            };
        }

        /// <summary>
        /// A text of several code points: the text itself, the name of the emoji if the text
        /// is an emoji, and each of the code points.
        /// </summary>
        private object GetSequenceResult(string text, EmojiInfo emoji)
        {
            var sample = Answer(text);
            sample.Style = NodeStyles.CharSample;
            var result = new List<object> { sample };
            if (emoji != null)
            {
                result.Add(Answer(emoji.Name));
                result.Add(GetEmojiTable(emoji, text, isCard: false));
                AddKeywords(result, emoji);
            }

            result.Add(GetResult(text));
            return result;
        }

        /// <summary>
        /// A card for an emoji of several code points. A click on the code points displays each of them.
        /// </summary>
        private static Node GetEmojiCard(EmojiInfo emoji)
        {
            var sample = Answer(emoji.Text);
            sample.Style = NodeStyles.CharSample;
            var list = new List<object>
            {
                sample,
                Answer(emoji.Name),
                GetEmojiTable(emoji, emoji.Text, isCard: true)
            };
            AddKeywords(list, emoji);

            return new Node
            {
                Text = "Emoji",
                Style = NodeStyles.Card,
                List = list
            };
        }

        private static Node GetEmojiTable(EmojiInfo emoji, string text, bool isCard)
        {
            var codePoints = text.EnumerateCodePoints();
            var codePointsText = string.Join(" ", codePoints.Select(c => $"U+{c:X4}"));
            var group = GetGroupText(emoji);
            var pairs = new List<(string, string)>
            {
                ("Code points:", codePointsText),
                ("Group:", group),
                ("Added in:", "Emoji " + emoji.EmojiVersion)
            };

            // The escape and the bytes of a family are several times as wide as the rest of a card.
            if (!isCard)
            {
                pairs.Add(("Escape:", string.Concat(codePoints.Select(GetEscapeString))));
                pairs.Add(("UTF-8:", GetUtf8(text)));
            }

            return NameValueTable(null, right =>
            {
                right.Style = NodeStyles.Fixed;
                if (right.Text == group)
                {
                    right.SearchLink = GetGroupLink(emoji);
                }
                else if (isCard && right.Text == codePointsText)
                {
                    right.SearchLink = emoji.Text;
                }
            }, entries: pairs.ToArray());
        }

        private static string GetGroupText(EmojiInfo emoji) => emoji.Group + ", " + emoji.Subgroup;

        private static string GetGroupLink(EmojiInfo emoji) => EmojiPrefix + " " + emoji.Subgroup;

        private static void AddKeywords(List<object> list, EmojiInfo emoji)
        {
            if (emoji.Keywords.Count == 0)
            {
                return;
            }

            list.Add(new Node
            {
                Kind = NodeKinds.Paragraph,
                Style = NodeStyles.Keywords,
                Text = "Keywords: " + string.Join(", ", emoji.Keywords)
            });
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

            var emoji = EmojiDatabase.Find(value);
            string group = null;
            if (emoji != null)
            {
                // The emoji form of a character that also has a text form is the character and a
                // variation selector: U+2764 HEAVY BLACK HEART and U+FE0F are the emoji "red heart".
                pairs.Add(("Emoji:", emoji.Text == text ? emoji.Name : emoji.Text + " " + emoji.Name));
                group = GetGroupText(emoji);
                pairs.Add(("Group:", group));
            }

            result.Add(NameValueTable(null, right =>
            {
                right.Style = NodeStyles.Fixed;
                if (block.Name != null && right.Text == block.Name)
                {
                    right.SearchLink = block.Name;
                }
                else if (group != null && right.Text == group)
                {
                    right.SearchLink = GetGroupLink(emoji);
                }
            }, entries: pairs.ToArray()));

            if (emoji != null)
            {
                AddKeywords(result, emoji);
            }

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
