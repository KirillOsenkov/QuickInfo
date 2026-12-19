using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace QuickInfo
{
    /// <summary>
    /// The emoji of the Unicode Standard with their names, groups and keywords. An emoji is one
    /// code point (U+1F352 cherries) or a sequence of code points that is displayed as one picture:
    /// lime is U+1F34B LEMON, U+200D ZERO WIDTH JOINER and U+1F7E9 LARGE GREEN SQUARE.
    /// </summary>
    /// <remarks>
    /// The data is read from two files that are embedded in this assembly:
    /// Resources\Unicode\emoji-test.txt, from https://www.unicode.org/Public/{version}/emoji/,
    /// has the emoji, their names and their groups. Resources\Unicode\annotations\en.xml, from
    /// common/annotations/en.xml of https://github.com/unicode-org/cldr, has the keywords.
    /// To update, replace the two files. No code change is needed as long as the format is the same.
    /// </remarks>
    public static class EmojiDatabase
    {
        private const string EmojiResource = "QuickInfo.Unicode.emoji-test.txt";
        private const string AnnotationsResource = "QuickInfo.Unicode.annotations.en.xml";

        // U+FE0F VARIATION SELECTOR-16 requests the emoji form of a character that also has a text form.
        // The emoji are compared without it: the keywords file has no selectors, and text that is
        // typed or pasted can have a selector or not.
        private const string VariationSelector = "\uFE0F";

        private const int FirstSkinTone = 0x1F3FB;
        private const int LastSkinTone = 0x1F3FF;

        // The characters between the words of a name: "flag: Côte d’Ivoire", "Japanese “here” button", "food-fruit".
        private const string Separators = ":,;()[]“”\"’'-&!.?/";

        // The shortest word of a query that is searched for as the start of a word.
        private const int MinLengthOfStartOfWord = 3;

        private const int FirstRegionalIndicator = 0x1F1E6;
        private const int LastRegionalIndicator = 0x1F1FF;
        private const int FirstTagLetter = 0xE0061;
        private const int LastTagLetter = 0xE007A;

        // Other names of countries, and adjectives such as "American", by the region code that
        // the flag has in its code points. The keywords file has only the word "flag" for a flag, and
        // the name of a flag is the name that CLDR uses: "United States", "Türkiye", "Czechia".
        // A word that is the start of a word of the name, such as "Czech" or "Thai", is found without
        // this list. The list is not complete: it has the names that differ and the larger countries.
        private static readonly Dictionary<string, string[]> otherNamesOfFlags = new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            ["US"] = new[] { "USA", "US", "America", "American" },
            ["GB"] = new[] { "UK", "Britain", "British", "Great Britain", "Union Jack" },
            ["GBENG"] = new[] { "English" },
            ["GBSCT"] = new[] { "Scottish" },
            ["GBWLS"] = new[] { "Welsh" },
            ["EU"] = new[] { "EU" },
            ["UN"] = new[] { "UN" },
            ["AE"] = new[] { "UAE" },
            ["AR"] = new[] { "Argentine", "Argentinian" },
            ["AT"] = new[] { "Austrian" },
            ["AU"] = new[] { "Australian" },
            ["BE"] = new[] { "Belgian" },
            ["BR"] = new[] { "Brazilian" },
            ["BY"] = new[] { "Belarusian" },
            ["CA"] = new[] { "Canadian" },
            ["CD"] = new[] { "DRC", "DR Congo", "Democratic Republic of the Congo" },
            ["CG"] = new[] { "Republic of the Congo" },
            ["CH"] = new[] { "Swiss" },
            ["CI"] = new[] { "Ivory Coast" },
            ["CN"] = new[] { "Chinese", "PRC" },
            ["CV"] = new[] { "Cabo Verde" },
            ["CZ"] = new[] { "Czech Republic" },
            ["DE"] = new[] { "German", "Deutschland" },
            ["DK"] = new[] { "Danish" },
            ["EG"] = new[] { "Egyptian" },
            ["ES"] = new[] { "Spanish" },
            ["FI"] = new[] { "Finnish" },
            ["FR"] = new[] { "French" },
            ["GR"] = new[] { "Greek" },
            ["HU"] = new[] { "Hungarian" },
            ["ID"] = new[] { "Indonesian" },
            ["IE"] = new[] { "Irish" },
            ["IL"] = new[] { "Israeli" },
            ["IN"] = new[] { "Indian" },
            ["IR"] = new[] { "Iranian", "Persia", "Persian" },
            ["IT"] = new[] { "Italian" },
            ["JP"] = new[] { "Japanese" },
            ["KP"] = new[] { "DPRK" },
            ["KR"] = new[] { "Korean" },
            ["MX"] = new[] { "Mexican" },
            ["NL"] = new[] { "Holland", "Dutch" },
            ["NO"] = new[] { "Norwegian" },
            ["NZ"] = new[] { "NZ" },
            ["PH"] = new[] { "Filipino" },
            ["PL"] = new[] { "Polish" },
            ["PT"] = new[] { "Portuguese" },
            ["RO"] = new[] { "Romanian" },
            ["RU"] = new[] { "Russian" },
            ["SE"] = new[] { "Swedish" },
            ["SZ"] = new[] { "Swaziland" },
            ["TL"] = new[] { "East Timor" },
            ["TR"] = new[] { "Turkey", "Turkish" },
            ["UA"] = new[] { "Ukrainian" },
            ["VA"] = new[] { "Holy See" },
            ["VN"] = new[] { "Vietnamese" },
            ["ZA"] = new[] { "South African" },
        };

        private static readonly Lazy<Data> data = new Lazy<Data>(Load);

        /// <summary>The version of Unicode Emoji of the embedded emoji-test.txt.</summary>
        public static Version Version => data.Value.Version;

        /// <summary>All emoji in the order of emoji-test.txt, which is the order of an emoji keyboard.</summary>
        public static IReadOnlyList<EmojiInfo> All => data.Value.All;

        /// <summary>The groups of emoji, such as "Food &amp; Drink" with the subgroup "food-fruit".</summary>
        public static IReadOnlyList<EmojiGroup> Groups => data.Value.Groups;

        /// <summary>
        /// Returns the emoji that the text is, or null. The text is compared without variation selectors.
        /// </summary>
        public static EmojiInfo Find(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return null;
            }

            data.Value.ByKey.TryGetValue(GetKey(text), out var emoji);
            return emoji;
        }

        /// <summary>
        /// Returns the emoji that is this one code point, alone or with a variation selector, or null.
        /// </summary>
        public static EmojiInfo Find(int codePoint)
        {
            if (codePoint < 0 || codePoint > UnicodeDatabase.MaxCodePoint || (codePoint >= 0xD800 && codePoint <= 0xDFFF))
            {
                return null;
            }

            return Find(char.ConvertFromUtf32(codePoint));
        }

        /// <summary>
        /// Returns the flag of a region by its code of two letters (ISO 3166-1 alpha-2, such as "UA"), or null.
        /// A flag is the two letters of the code as regional indicator symbols.
        /// </summary>
        public static EmojiInfo FindFlag(string regionCode)
        {
            if (regionCode == null || regionCode.Length != 2)
            {
                return null;
            }

            var text = new StringBuilder();
            foreach (char c in regionCode.ToUpperInvariant())
            {
                if (c < 'A' || c > 'Z')
                {
                    return null;
                }

                text.Append(char.ConvertFromUtf32(FirstRegionalIndicator + c - 'A'));
            }

            return Find(text.ToString());
        }

        /// <summary>
        /// The region code that a flag has in its code points: "UA" for two regional indicator symbols,
        /// "GBSCT" for the tag letters of the flag of Scotland. Null for an emoji that is not such a flag.
        /// </summary>
        private static string GetRegionCode(IReadOnlyList<int> codePoints)
        {
            if (codePoints.Count == 2 && codePoints.All(c => c >= FirstRegionalIndicator && c <= LastRegionalIndicator))
            {
                return string.Concat(codePoints.Select(c => (char)('A' + c - FirstRegionalIndicator)));
            }

            var tagLetters = codePoints.Where(c => c >= FirstTagLetter && c <= LastTagLetter).ToArray();
            if (tagLetters.Length > 0)
            {
                return string.Concat(tagLetters.Select(c => (char)('A' + c - FirstTagLetter)));
            }

            return null;
        }

        /// <summary>
        /// Returns the emoji of a group or of a subgroup by its name ("Food &amp; Drink", "food-fruit"),
        /// or null if there is no group with this name. Case and punctuation are ignored.
        /// </summary>
        public static IReadOnlyList<EmojiInfo> FindGroup(string name)
        {
            var key = string.Join(" ", GetWords(name));
            if (key.Length == 0)
            {
                return null;
            }

            data.Value.ByGroup.TryGetValue(key, out var emoji);
            return emoji;
        }

        /// <summary>
        /// Finds the emoji that have every word of the query at the start of a word of their name,
        /// of their keywords or of their group. The best matches are first.
        /// </summary>
        public static IReadOnlyList<EmojiMatch> Search(string query)
        {
            var words = GetWords(query);
            if (words.Count == 0)
            {
                return Array.Empty<EmojiMatch>();
            }

            var data = EmojiDatabase.data.Value;
            var name = string.Join(" ", words);
            var matches = SortedSearch
                .FindItems(data.Index, words, t => t.Item1, t => t.Item2)
                .Select(i => new EmojiMatch(data.All[i], GetRank(data.All[i], words, name)))
                .ToList();

            // A word of one or two letters is found as a whole word only. As the start of a word it
            // would find emoji that have nothing to do with the query: "wo shi" is pinyin, and it is
            // also the start of the keywords "woman" and "shirt" of the emoji "woman’s clothes".
            var shortWords = words.Where(w => w.Length < MinLengthOfStartOfWord).ToArray();
            if (shortWords.Length > 0)
            {
                matches.RemoveAll(m => !shortWords.All(w =>
                    Array.IndexOf(m.Emoji.KeywordWords, w) != -1 ||
                    Array.IndexOf(m.Emoji.GroupWords, w) != -1));
            }

            // "astronaut" finds the astronaut and not its five skin tones.
            // "astronaut dark" finds the skin tones, because nothing else has both words.
            if (matches.Any(m => !m.Emoji.HasSkinTone))
            {
                matches.RemoveAll(m => m.Emoji.HasSkinTone);
            }

            matches.Sort((left, right) =>
            {
                int result = left.Rank.CompareTo(right.Rank);
                return result != 0 ? result : left.Emoji.Order.CompareTo(right.Emoji.Order);
            });
            return matches;
        }

        private static int GetRank(EmojiInfo emoji, IReadOnlyList<string> words, string name)
        {
            if (emoji.NameKey == name)
            {
                return EmojiMatch.Name;
            }

            if (words.All(w => Array.IndexOf(emoji.NameWords, w) != -1))
            {
                return EmojiMatch.WordsOfName;
            }

            if (words.All(w => Array.IndexOf(emoji.KeywordWords, w) != -1))
            {
                return EmojiMatch.Keywords;
            }

            if (words.All(w => emoji.NameWords.Any(n => n.StartsWith(w, StringComparison.Ordinal))))
            {
                return EmojiMatch.StartOfWordsOfName;
            }

            if (words.All(w => emoji.KeywordWords.Any(k => k.StartsWith(w, StringComparison.Ordinal))))
            {
                return EmojiMatch.StartOfKeywords;
            }

            return EmojiMatch.Group;
        }

        /// <summary>
        /// The words of a name or of a query, in upper case and without accents:
        /// FLAG, COTE, D and IVOIRE for "flag: Côte d’Ivoire".
        /// </summary>
        internal static IReadOnlyList<string> GetWords(string text)
        {
            var words = new List<string>();
            if (string.IsNullOrWhiteSpace(text))
            {
                return words;
            }

            try
            {
                text = text.Normalize(NormalizationForm.FormD);
            }
            catch (ArgumentException)
            {
                // text with half of a surrogate pair is not the name of an emoji
                return words;
            }

            var word = new StringBuilder();
            foreach (char c in text)
            {
                if (char.IsWhiteSpace(c) || Separators.IndexOf(c) != -1)
                {
                    if (word.Length > 0)
                    {
                        words.Add(word.ToString());
                        word.Clear();
                    }
                }
                else if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                {
                    word.Append(char.ToUpperInvariant(c));
                }
            }

            if (word.Length > 0)
            {
                words.Add(word.ToString());
            }

            return words;
        }

        private static string GetKey(string text)
        {
            return text.Replace(VariationSelector, "");
        }

        private static Data Load()
        {
            var keywords = ReadKeywords();
            var result = new Data();
            var all = new List<EmojiInfo>();
            var groups = new List<EmojiGroup>();
            var byGroup = new Dictionary<string, List<EmojiInfo>>(StringComparer.Ordinal);

            List<string> subgroups = null;
            string group = null;
            string subgroup = null;
            string[] groupWords = Array.Empty<string>();

            using (var reader = new StreamReader(OpenResource(EmojiResource), Encoding.UTF8))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    if (line.StartsWith("#", StringComparison.Ordinal))
                    {
                        if (TryGetValue(line, "# Version:", out var version))
                        {
                            result.Version = new Version(version);
                        }
                        else if (TryGetValue(line, "# group:", out var groupName))
                        {
                            group = groupName;
                            subgroups = new List<string>();
                            groups.Add(new EmojiGroup(group, subgroups));
                        }
                        else if (TryGetValue(line, "# subgroup:", out var subgroupName))
                        {
                            if (subgroups == null)
                            {
                                throw new InvalidDataException($"emoji-test.txt has the subgroup {subgroupName} before the first group.");
                            }

                            subgroup = subgroupName;
                            subgroups.Add(subgroup);
                            groupWords = GetWords(group + " " + subgroup).Distinct().ToArray();
                        }

                        continue;
                    }

                    // 1F34B 200D 1F7E9 ; fully-qualified # 🍋‍🟩 E15.1 lime
                    var match = emojiLine.Match(line);
                    if (!match.Success)
                    {
                        if (line.Trim().Length > 0)
                        {
                            throw new InvalidDataException("emoji-test.txt has a line in an unknown format: " + line);
                        }

                        continue;
                    }

                    // The other forms have the same emoji without some of its variation selectors.
                    var status = match.Groups["status"].Value;
                    if (status != "fully-qualified" && status != "component")
                    {
                        continue;
                    }

                    if (subgroup == null)
                    {
                        throw new InvalidDataException("emoji-test.txt has an emoji before the first subgroup: " + line);
                    }

                    var codePoints = match.Groups["codePoints"].Value
                        .Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)
                        .Select(c => int.Parse(c, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture))
                        .ToArray();
                    var text = string.Concat(codePoints.Select(char.ConvertFromUtf32));
                    var key = GetKey(text);
                    if (result.ByKey.ContainsKey(key))
                    {
                        throw new InvalidDataException("emoji-test.txt has an emoji twice: " + line);
                    }

                    var emoji = new EmojiInfo
                    {
                        Text = text,
                        CodePoints = codePoints,
                        Name = match.Groups["name"].Value.Trim(),
                        EmojiVersion = match.Groups["version"].Value,
                        Group = group,
                        Subgroup = subgroup,
                        IsComponent = status == "component",
                        HasSkinTone = codePoints.Length > 1 && codePoints.Any(c => c >= FirstSkinTone && c <= LastSkinTone),
                        Order = all.Count,
                        Key = key,
                        GroupWords = groupWords
                    };

                    var keyCodePoints = key.EnumerateCodePoints();
                    emoji.CodePoint = keyCodePoints.Length == 1 ? keyCodePoints[0] : -1;

                    all.Add(emoji);
                    result.ByKey.Add(key, emoji);
                    Add(byGroup, group, emoji);
                    Add(byGroup, subgroup, emoji);
                }
            }

            if (result.Version == null || all.Count == 0)
            {
                throw new InvalidDataException("emoji-test.txt has no version or no emoji.");
            }

            foreach (var emoji in all)
            {
                if (!keywords.TryGetValue(emoji.Key, out var words) && emoji.HasSkinTone)
                {
                    // An emoji with a skin tone has the keywords of the emoji without it.
                    var withoutSkinTone = string.Concat(GetKey(emoji.Text)
                        .EnumerateCodePoints()
                        .Where(c => c < FirstSkinTone || c > LastSkinTone)
                        .Select(char.ConvertFromUtf32));
                    keywords.TryGetValue(withoutSkinTone, out words);
                }

                var regionCode = GetRegionCode(emoji.CodePoints);
                if (regionCode != null && otherNamesOfFlags.TryGetValue(regionCode, out var otherNames))
                {
                    words = (words ?? Array.Empty<string>()).Concat(otherNames).ToArray();
                }

                emoji.Keywords = words ?? Array.Empty<string>();

                var nameWords = GetWords(emoji.Name);
                emoji.NameKey = string.Join(" ", nameWords);
                emoji.NameWords = nameWords.Distinct().ToArray();
                emoji.KeywordWords = emoji.NameWords
                    .Concat(emoji.Keywords.SelectMany(GetWords))
                    .Distinct()
                    .ToArray();
            }

            result.All = all;
            result.Groups = groups;
            result.ByGroup = byGroup.ToDictionary(g => g.Key, g => (IReadOnlyList<EmojiInfo>)g.Value, StringComparer.Ordinal);
            result.Index = SortedSearch.CreateIndex(
                all.Select(e => (e, e.Order)),
                e => e.KeywordWords.Concat(e.GroupWords).Distinct());
            return result;
        }

        private static readonly Regex emojiLine = new Regex(
            @"^(?<codePoints>[0-9A-F ]+);\s*(?<status>[a-z-]+)\s*#\s*\S+\s+E(?<version>\d+\.\d+)\s+(?<name>.+)$",
            RegexOptions.CultureInvariant);

        private static bool TryGetValue(string line, string prefix, out string value)
        {
            if (line.StartsWith(prefix, StringComparison.Ordinal))
            {
                value = line.Substring(prefix.Length).Trim();
                return true;
            }

            value = null;
            return false;
        }

        private static void Add(Dictionary<string, List<EmojiInfo>> byGroup, string name, EmojiInfo emoji)
        {
            var key = string.Join(" ", GetWords(name));
            if (!byGroup.TryGetValue(key, out var list))
            {
                list = new List<EmojiInfo>();
                byGroup.Add(key, list);
            }

            list.Add(emoji);
        }

        /// <summary>
        /// Reads the keywords of each emoji from the lines
        /// &lt;annotation cp="🍋"&gt;citrus | fruit | lemon | sour&lt;/annotation&gt;.
        /// The lines with type="tts" have the name, which emoji-test.txt has as well.
        /// </summary>
        private static Dictionary<string, string[]> ReadKeywords()
        {
            var result = new Dictionary<string, string[]>(StringComparer.Ordinal);

            // The file names a DTD, which is not read.
            var settings = new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Ignore,
                XmlResolver = null
            };

            using (var stream = OpenResource(AnnotationsResource))
            using (var reader = XmlReader.Create(stream, settings))
            {
                reader.MoveToContent();
                while (!reader.EOF)
                {
                    if (reader.NodeType != XmlNodeType.Element || reader.Name != "annotation")
                    {
                        reader.Read();
                        continue;
                    }

                    var text = reader.GetAttribute("cp");
                    var type = reader.GetAttribute("type");

                    // after this call the reader is at the node that follows the element
                    var content = reader.ReadElementContentAsString();
                    if (text == null || type != null)
                    {
                        continue;
                    }

                    result[GetKey(text)] = content
                        .Split('|')
                        .Select(keyword => keyword.Trim())
                        .Where(keyword => keyword.Length > 0)
                        .ToArray();
                }
            }

            return result;
        }

        private static Stream OpenResource(string name)
        {
            var assembly = typeof(EmojiDatabase).Assembly;
            var stream = assembly.GetManifestResourceStream(name);
            if (stream == null)
            {
                throw new InvalidOperationException($"The resource {name} was not found in {assembly.GetName().Name}.");
            }

            return stream;
        }

        private sealed class Data
        {
            public Version Version;
            public IReadOnlyList<EmojiInfo> All;
            public IReadOnlyList<EmojiGroup> Groups;

            // by the text of the emoji without variation selectors
            public Dictionary<string, EmojiInfo> ByKey = new Dictionary<string, EmojiInfo>(StringComparer.Ordinal);

            // by the words of the name of a group or of a subgroup: "FOOD DRINK", "FOOD FRUIT"
            public Dictionary<string, IReadOnlyList<EmojiInfo>> ByGroup;

            // the words of the names, keywords and groups, sorted, each with the position of its emoji in All
            public (string, int)[] Index;
        }
    }

    /// <summary>
    /// An emoji: one code point or a sequence of code points that is displayed as one picture.
    /// </summary>
    public sealed class EmojiInfo
    {
        internal EmojiInfo()
        {
        }

        /// <summary>The emoji as text, with the variation selectors of its fully-qualified form.</summary>
        public string Text { get; internal set; }

        public IReadOnlyList<int> CodePoints { get; internal set; }

        /// <summary>
        /// The code point of an emoji that is one code point, alone or with a variation selector;
        /// -1 for an emoji of several code points.
        /// </summary>
        public int CodePoint { get; internal set; }

        /// <summary>The short name of CLDR: "lime", "flag: Ukraine", "astronaut: dark skin tone".</summary>
        public string Name { get; internal set; }

        /// <summary>The version of Unicode Emoji that added the emoji: "15.1".</summary>
        public string EmojiVersion { get; internal set; }

        /// <summary>"Food &amp; Drink"</summary>
        public string Group { get; internal set; }

        /// <summary>"food-fruit"</summary>
        public string Subgroup { get; internal set; }

        /// <summary>The keywords of CLDR, such as "citrus" and "tropical" for lime. Flags have none.</summary>
        public IReadOnlyList<string> Keywords { get; internal set; }

        /// <summary>True for the skin tones and the hair styles, which are parts of other emoji.</summary>
        public bool IsComponent { get; internal set; }

        /// <summary>True for a sequence with a skin tone, such as "astronaut: dark skin tone".</summary>
        public bool HasSkinTone { get; internal set; }

        // the position in EmojiDatabase.All
        internal int Order;

        // the text without variation selectors
        internal string Key;

        // the words in upper case and without accents; KeywordWords has the words of the name as well
        internal string NameKey;
        internal string[] NameWords;
        internal string[] KeywordWords;
        internal string[] GroupWords;

        public override string ToString() => $"{Text} {Name}";
    }

    /// <summary>
    /// A group of emoji-test.txt with the names of its subgroups.
    /// </summary>
    public sealed class EmojiGroup
    {
        internal EmojiGroup(string name, IReadOnlyList<string> subgroups)
        {
            Name = name;
            Subgroups = subgroups;
        }

        public string Name { get; }

        public IReadOnlyList<string> Subgroups { get; }
    }

    /// <summary>
    /// An emoji that was found by <see cref="EmojiDatabase.Search"/>, and how well it matches the query.
    /// </summary>
    public readonly struct EmojiMatch
    {
        /// <summary>The query is the name.</summary>
        public const int Name = 0;

        /// <summary>Every word of the query is a word of the name.</summary>
        public const int WordsOfName = 1;

        /// <summary>
        /// Every word of the query is a word of the name or of the keywords. A whole keyword is a
        /// better match than the start of a word of a name: "lol" is the face with tears of joy
        /// before it is the lollipop.
        /// </summary>
        public const int Keywords = 2;

        /// <summary>Every word of the query is the start of a word of the name.</summary>
        public const int StartOfWordsOfName = 3;

        /// <summary>Every word of the query is the start of a word of the name or of the keywords.</summary>
        public const int StartOfKeywords = 4;

        /// <summary>A word of the query is found only in the name of the group or of the subgroup.</summary>
        public const int Group = 5;

        public EmojiMatch(EmojiInfo emoji, int rank)
        {
            Emoji = emoji;
            Rank = rank;
        }

        public EmojiInfo Emoji { get; }

        /// <summary>One of the constants of this type. A lower value is a better match.</summary>
        public int Rank { get; }
    }
}
