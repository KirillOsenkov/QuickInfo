using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Xunit;

namespace QuickInfo.Tests
{
    public class UnicodeDatabaseTests
    {
        [Fact]
        public void VersionIsAtLeast18()
        {
            Assert.True(UnicodeDatabase.Version >= new Version(18, 0, 0), UnicodeDatabase.Version.ToString());
        }

        [Theory]
        [InlineData(0x41, "LATIN CAPITAL LETTER A")]
        [InlineData(0x1F352, "CHERRIES")]
        [InlineData(0x1D800, "SIGNWRITING HAND-FIST INDEX")]
        // Listed in DerivedName.txt one by one.
        [InlineData(0xAC00, "HANGUL SYLLABLE GA")]
        [InlineData(0xD7A3, "HANGUL SYLLABLE HIH")]
        // Listed in DerivedName.txt as a pattern for a range.
        [InlineData(0x3400, "CJK UNIFIED IDEOGRAPH-3400")]
        [InlineData(0x4E00, "CJK UNIFIED IDEOGRAPH-4E00")]
        [InlineData(0x2EBF0, "CJK UNIFIED IDEOGRAPH-2EBF0")]
        [InlineData(0xFA0E, "CJK COMPATIBILITY IDEOGRAPH-FA0E")]
        [InlineData(0x17000, "TANGUT IDEOGRAPH-17000")]
        // Added in Unicode 16.0 and 18.0.
        [InlineData(0x1FAE9, "FACE WITH BAGS UNDER EYES")]
        [InlineData(0x3D000, "SMALL SEAL CHARACTER-3D000")]
        public void Name(int codePoint, string expected)
        {
            Assert.Equal(expected, UnicodeDatabase.GetName(codePoint));
        }

        [Theory]
        [InlineData(0x0)]       // control
        [InlineData(0xD800)]    // surrogate
        [InlineData(0xE000)]    // private use
        [InlineData(0xF0000)]   // private use, plane 15
        [InlineData(0x2FE0)]    // unassigned
        [InlineData(0x10FFFF)]  // noncharacter
        [InlineData(-1)]
        [InlineData(0x110000)]
        public void CodePointWithoutName(int codePoint)
        {
            Assert.Null(UnicodeDatabase.GetName(codePoint));
        }

        [Theory]
        [InlineData(0x41, UnicodeCategory.UppercaseLetter, "Lu")]
        [InlineData(0x61, UnicodeCategory.LowercaseLetter, "Ll")]
        [InlineData(0x30, UnicodeCategory.DecimalDigitNumber, "Nd")]
        [InlineData(0x20, UnicodeCategory.SpaceSeparator, "Zs")]
        [InlineData(0x0, UnicodeCategory.Control, "Cc")]
        [InlineData(0x301, UnicodeCategory.NonSpacingMark, "Mn")]
        [InlineData(0x20DD, UnicodeCategory.EnclosingMark, "Me")]
        [InlineData(0x4E00, UnicodeCategory.OtherLetter, "Lo")]
        [InlineData(0x1F352, UnicodeCategory.OtherSymbol, "So")]
        [InlineData(0xD800, UnicodeCategory.Surrogate, "Cs")]
        [InlineData(0xE000, UnicodeCategory.PrivateUse, "Co")]
        [InlineData(0x2FE0, UnicodeCategory.OtherNotAssigned, "Cn")]
        [InlineData(0x10FFFF, UnicodeCategory.OtherNotAssigned, "Cn")]
        [InlineData(-1, UnicodeCategory.OtherNotAssigned, "Cn")]
        [InlineData(0x110000, UnicodeCategory.OtherNotAssigned, "Cn")]
        public void Category(int codePoint, UnicodeCategory expected, string expectedShortName)
        {
            var category = UnicodeDatabase.GetCategory(codePoint);
            Assert.Equal(expected, category);
            Assert.Equal(expectedShortName, category.GetShortName());
        }

        [Fact]
        public void EveryCategoryHasItsOwnShortName()
        {
            var categories = (UnicodeCategory[])Enum.GetValues(typeof(UnicodeCategory));
            var shortNames = categories.Select(c => c.GetShortName()).ToArray();

            Assert.Equal(30, categories.Length);
            Assert.All(shortNames, shortName => Assert.Equal(2, shortName.Length));
            Assert.Equal(shortNames.Length, shortNames.Distinct().Count());
        }

        [Theory]
        [InlineData(0x41, "Basic Latin", 0x0, 0x7F)]
        [InlineData(0x1F352, "Miscellaneous Symbols and Pictographs", 0x1F300, 0x1F5FF)]
        [InlineData(0x3D000, "Seal", 0x3D000, 0x3FC3F)]
        [InlineData(0x10FFFF, "Supplementary Private Use Area-B", 0x100000, 0x10FFFF)]
        public void Block(int codePoint, string expectedName, int expectedFirst, int expectedLast)
        {
            var block = UnicodeDatabase.GetBlock(codePoint);
            Assert.Equal(expectedName, block.Name);
            Assert.Equal(expectedFirst, block.FirstCodePoint);
            Assert.Equal(expectedLast, block.LastCodePoint);
            Assert.True(block.Contains(codePoint));
            Assert.Equal(expectedLast - expectedFirst + 1, block.CodePoints.Count());
        }

        [Theory]
        [InlineData(0x2FE0)]
        [InlineData(-1)]
        [InlineData(0x110000)]
        public void CodePointWithoutBlock(int codePoint)
        {
            Assert.Null(UnicodeDatabase.GetBlock(codePoint).Name);
        }

        [Fact]
        public void BlocksAreSortedAndDoNotOverlap()
        {
            var blocks = UnicodeDatabase.Blocks;

            Assert.Equal("Basic Latin", blocks[0].Name);
            for (int i = 1; i < blocks.Count; i++)
            {
                Assert.True(blocks[i].FirstCodePoint > blocks[i - 1].LastCodePoint, blocks[i].ToString());
            }
        }

        // The Unicode processor builds its search index from the code points of all blocks.
        [Fact]
        public void EveryCodePointWithNameIsInBlock()
        {
            for (int codePoint = 0; codePoint <= UnicodeDatabase.MaxCodePoint; codePoint++)
            {
                if (UnicodeDatabase.GetName(codePoint) != null)
                {
                    Assert.True(UnicodeDatabase.GetBlock(codePoint).Name != null, $"U+{codePoint:X4}");
                }
            }
        }
    }

    public class EmojiDatabaseTests
    {
        private const string Lime = "\U0001F34B\u200D\U0001F7E9";

        [Fact]
        public void VersionIsVersionOfUnicodeData()
        {
            Assert.Equal(UnicodeDatabase.Version.Major, EmojiDatabase.Version.Major);
            Assert.Equal(UnicodeDatabase.Version.Minor, EmojiDatabase.Version.Minor);
        }

        [Fact]
        public void EmojiOfSeveralCodePoints()
        {
            var lime = EmojiDatabase.Find(Lime);
            Assert.Equal("lime", lime.Name);
            Assert.Equal(Lime, lime.Text);
            Assert.Equal(new[] { 0x1F34B, 0x200D, 0x1F7E9 }, lime.CodePoints);
            Assert.Equal(-1, lime.CodePoint);
            Assert.Equal("15.1", lime.EmojiVersion);
            Assert.Equal("Food & Drink", lime.Group);
            Assert.Equal("food-fruit", lime.Subgroup);
            Assert.Contains("citrus", lime.Keywords);
            Assert.False(lime.HasSkinTone);
            Assert.False(lime.IsComponent);
        }

        [Fact]
        public void EmojiOfOneCodePoint()
        {
            var cherries = EmojiDatabase.Find(0x1F352);
            Assert.Equal("cherries", cherries.Name);
            Assert.Equal(0x1F352, cherries.CodePoint);
            Assert.Same(cherries, EmojiDatabase.Find("\U0001F352"));
        }

        [Fact]
        public void EmojiIsFoundWithAndWithoutVariationSelector()
        {
            // U+2764 HEAVY BLACK HEART is the emoji "red heart" when U+FE0F follows it
            var heart = EmojiDatabase.Find("\u2764\uFE0F");
            Assert.Equal("red heart", heart.Name);
            Assert.Equal("\u2764\uFE0F", heart.Text);
            Assert.Equal(0x2764, heart.CodePoint);
            Assert.Same(heart, EmojiDatabase.Find("\u2764"));
            Assert.Same(heart, EmojiDatabase.Find(0x2764));

            var keycap = EmojiDatabase.Find("1\uFE0F\u20E3");
            Assert.Equal("keycap: 1", keycap.Name);
            Assert.Equal(-1, keycap.CodePoint);
            Assert.Same(keycap, EmojiDatabase.Find("1\u20E3"));

            // the snowflake of the polar bear has a variation selector
            Assert.Equal("polar bear", EmojiDatabase.Find("\U0001F43B\u200D\u2744").Name);
        }

        [Fact]
        public void FlagHasNameAndOtherNamesAsKeywords()
        {
            var flag = EmojiDatabase.Find("\U0001F1FA\U0001F1E6");
            Assert.Equal("flag: Ukraine", flag.Name);
            Assert.Equal("Flags", flag.Group);
            Assert.Equal("country-flag", flag.Subgroup);
            Assert.Equal(new[] { "Ukrainian" }, flag.Keywords);

            // the keywords file has nothing for a flag, so a flag without other names has no keywords
            Assert.Empty(EmojiDatabase.Find("\U0001F1F9\U0001F1FB").Keywords);
        }

        [Theory]
        [InlineData("usa", "flag: United States")]
        [InlineData("US", "flag: United States")]
        [InlineData("america", "flag: United States")]
        [InlineData("american flag", "flag: United States")]
        [InlineData("uk", "flag: United Kingdom")]
        [InlineData("britain", "flag: United Kingdom")]
        [InlineData("great britain", "flag: United Kingdom")]
        [InlineData("british flag", "flag: United Kingdom")]
        [InlineData("english", "flag: England")]
        [InlineData("scottish flag", "flag: Scotland")]
        [InlineData("welsh", "flag: Wales")]
        [InlineData("turkey", "flag: Türkiye")]
        [InlineData("turkiye", "flag: Türkiye")]
        [InlineData("czech republic", "flag: Czechia")]
        [InlineData("holland", "flag: Netherlands")]
        [InlineData("dutch", "flag: Netherlands")]
        [InlineData("ivory coast", "flag: Côte d’Ivoire")]
        [InlineData("swaziland", "flag: Eswatini")]
        [InlineData("east timor", "flag: Timor-Leste")]
        [InlineData("ukrainian", "flag: Ukraine")]
        [InlineData("german flag", "flag: Germany")]
        [InlineData("burma", "flag: Myanmar (Burma)")]
        public void FlagIsFoundByOtherNameOfCountry(string query, string expectedName)
        {
            Assert.Contains(EmojiDatabase.Search(query), m => m.Emoji.Name == expectedName);
        }

        [Fact]
        public void EveryOtherNameOfFlagFindsOneFlag()
        {
            // The list of other names has 56 region codes. A code that no flag has would add
            // its names to no emoji, and the number of flags with keywords would be lower.
            // The flags of the subgroup "flag", such as the pirate flag, have keywords of the keywords file.
            var flags = EmojiDatabase.All.Where(e => e.Group == "Flags" && e.Subgroup != "flag" && e.Keywords.Count > 0).ToArray();
            Assert.Equal(56, flags.Length);
            foreach (var flag in flags)
            {
                foreach (var keyword in flag.Keywords)
                {
                    Assert.Contains(EmojiDatabase.Search(keyword), m => m.Emoji == flag);
                }
            }
        }

        [Theory]
        [InlineData("UA", "flag: Ukraine")]
        [InlineData("ua", "flag: Ukraine")]
        [InlineData("US", "flag: United States")]
        [InlineData("GB", "flag: United Kingdom")]
        [InlineData("EU", "flag: European Union")]
        public void FlagOfRegionCode(string code, string expectedName)
        {
            Assert.Equal(expectedName, EmojiDatabase.FindFlag(code).Name);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("U")]
        [InlineData("USA")]
        [InlineData("U1")]
        [InlineData("ÜA")]
        // two letters that are not the code of a region
        [InlineData("ZZ")]
        public void TextThatIsNotRegionCode(string code)
        {
            Assert.Null(EmojiDatabase.FindFlag(code));
        }

        [Fact]
        public void EmojiWithSkinToneHasKeywordsOfEmojiWithoutIt()
        {
            var astronaut = EmojiDatabase.Find("\U0001F9D1\u200D\U0001F680");
            var withSkinTone = EmojiDatabase.Find("\U0001F9D1\U0001F3FD\u200D\U0001F680");
            Assert.Equal("astronaut", astronaut.Name);
            Assert.Equal("astronaut: medium skin tone", withSkinTone.Name);
            Assert.False(astronaut.HasSkinTone);
            Assert.True(withSkinTone.HasSkinTone);
            Assert.NotEmpty(astronaut.Keywords);
            Assert.Equal(astronaut.Keywords, withSkinTone.Keywords);

            // a skin tone alone is a part of other emoji
            var skinTone = EmojiDatabase.Find(0x1F3FD);
            Assert.Equal("medium skin tone", skinTone.Name);
            Assert.True(skinTone.IsComponent);
            Assert.False(skinTone.HasSkinTone);
        }

        [Theory]
        [InlineData("A")]
        [InlineData("1")]
        [InlineData("")]
        [InlineData(null)]
        [InlineData("\uFE0F")]
        [InlineData("\u200D")]
        [InlineData("\uD83C")]
        // a regional indicator alone is not a flag
        [InlineData("\U0001F1FA")]
        [InlineData("lime")]
        public void TextThatIsNotEmoji(string text)
        {
            Assert.Null(EmojiDatabase.Find(text));
        }

        [Theory]
        [InlineData(-1)]
        [InlineData(0x41)]
        [InlineData(0xD800)]
        [InlineData(0x110000)]
        public void CodePointThatIsNotEmoji(int codePoint)
        {
            Assert.Null(EmojiDatabase.Find(codePoint));
        }

        [Theory]
        [InlineData("lime", "lime")]
        [InlineData(" LIME ", "lime")]
        [InlineData("phoenix", "phoenix")]
        [InlineData("polar bear", "polar bear")]
        [InlineData("bear polar", "polar bear")]
        [InlineData("brown mushroom", "brown mushroom")]
        [InlineData("pirate flag", "pirate flag")]
        [InlineData("flag ukraine", "flag: Ukraine")]
        [InlineData("flag: Ukraine", "flag: Ukraine")]
        [InlineData("ukr", "flag: Ukraine")]
        // without the accent and the apostrophe
        [InlineData("cote d'ivoire", "flag: Côte d’Ivoire")]
        [InlineData("keycap 5", "keycap: 5")]
        [InlineData("keycap #", "keycap: #")]
        [InlineData("red heart", "red heart")]
        [InlineData("cat", "cat")]
        // a keyword
        [InlineData("margarita", "lime")]
        public void FirstEmojiThatIsFound(string query, string expectedName)
        {
            Assert.Equal(expectedName, EmojiDatabase.Search(query)[0].Emoji.Name);
        }

        [Fact]
        public void BetterMatchIsFirst()
        {
            var matches = EmojiDatabase.Search("lol");
            var face = matches.Single(m => m.Emoji.Name == "face with tears of joy");
            var lollipop = matches.Single(m => m.Emoji.Name == "lollipop");
            Assert.Equal(EmojiMatch.Keywords, face.Rank);
            Assert.Equal(EmojiMatch.StartOfWordsOfName, lollipop.Rank);

            Assert.Equal(EmojiMatch.Name, EmojiDatabase.Search("cat")[0].Rank);
            Assert.Equal(EmojiMatch.WordsOfName, EmojiDatabase.Search("cat").Single(m => m.Emoji.Name == "black cat").Rank);
            Assert.Equal(EmojiMatch.StartOfKeywords, EmojiDatabase.Search("citr").Single(m => m.Emoji.Name == "lime").Rank);

            // "fruit" is a keyword of the lime; the kiwi fruit has it in its name
            Assert.Equal(EmojiMatch.WordsOfName, EmojiDatabase.Search("fruit").Single(m => m.Emoji.Name == "kiwi fruit").Rank);
            Assert.Equal(EmojiMatch.Keywords, EmojiDatabase.Search("fruit").Single(m => m.Emoji.Name == "lime").Rank);

            // the matches are in the order of their ranks, and those of one rank in the order of emoji-test.txt
            var all = EmojiDatabase.All.ToList();
            for (int i = 1; i < matches.Count; i++)
            {
                Assert.True(matches[i - 1].Rank <= matches[i].Rank);
                if (matches[i - 1].Rank == matches[i].Rank)
                {
                    Assert.True(all.IndexOf(matches[i - 1].Emoji) < all.IndexOf(matches[i].Emoji));
                }
            }
        }

        [Fact]
        public void SkinTonesAreFoundOnlyWhenNothingElseIs()
        {
            Assert.Equal(
                new[] { "astronaut", "man astronaut", "woman astronaut" },
                EmojiDatabase.Search("astronaut").Select(m => m.Emoji.Name));

            var dark = EmojiDatabase.Search("astronaut dark");
            Assert.Equal(6, dark.Count);
            Assert.All(dark, m => Assert.True(m.Emoji.HasSkinTone));
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData(null)]
        [InlineData("xyzzy")]
        [InlineData(": - ,")]
        [InlineData("\uD83C")]
        // a word of one or two letters is found as a whole word only: these are the starts of "woman" and "shirt"
        [InlineData("wo shi")]
        public void QueryThatFindsNoEmoji(string query)
        {
            Assert.Empty(EmojiDatabase.Search(query));
        }

        [Fact]
        public void ShortWordIsFoundAsWholeWord()
        {
            var matches = EmojiDatabase.Search("ok");
            Assert.Contains(matches, m => m.Emoji.Name == "OK hand");
            Assert.DoesNotContain(matches, m => m.Rank == EmojiMatch.StartOfWordsOfName || m.Rank == EmojiMatch.StartOfKeywords);
        }

        [Fact]
        public void EveryEmojiIsFoundByItsName()
        {
            foreach (var emoji in EmojiDatabase.All)
            {
                var matches = EmojiDatabase.Search(emoji.Name);
                Assert.True(matches.Count > 0 && matches[0].Emoji == emoji && matches[0].Rank == EmojiMatch.Name, emoji.ToString());
                Assert.Same(emoji, EmojiDatabase.Find(emoji.Text));
            }
        }

        [Fact]
        public void Groups()
        {
            Assert.Equal(
                new[] { "Smileys & Emotion", "People & Body", "Component", "Animals & Nature", "Food & Drink", "Travel & Places", "Activities", "Objects", "Symbols", "Flags" },
                EmojiDatabase.Groups.Select(g => g.Name));
            Assert.Contains("food-fruit", EmojiDatabase.Groups.Single(g => g.Name == "Food & Drink").Subgroups);

            var fruit = EmojiDatabase.FindGroup("food-fruit");
            Assert.Contains(fruit, e => e.Name == "lime");
            Assert.All(fruit, e => Assert.Equal("food-fruit", e.Subgroup));
            Assert.Same(fruit, EmojiDatabase.FindGroup(" Food Fruit "));

            var food = EmojiDatabase.FindGroup("Food & Drink");
            Assert.True(food.Count > fruit.Count);
            Assert.All(food, e => Assert.Equal("Food & Drink", e.Group));

            Assert.Null(EmojiDatabase.FindGroup("fruit"));
            Assert.Null(EmojiDatabase.FindGroup(""));
            Assert.Null(EmojiDatabase.FindGroup(null));

            // every emoji is in the list of its group and of its subgroup
            Assert.Equal(EmojiDatabase.All.Count, EmojiDatabase.Groups.Sum(g => EmojiDatabase.FindGroup(g.Name).Count));
            Assert.Equal(EmojiDatabase.All.Count, EmojiDatabase.Groups.SelectMany(g => g.Subgroups).Sum(s => EmojiDatabase.FindGroup(s).Count));
        }

        [Fact]
        public void DataOfAllEmoji()
        {
            var all = EmojiDatabase.All;
            Assert.True(all.Count > 3900, all.Count.ToString());
            Assert.Equal(all.Count, all.Select(e => e.Text).Distinct().Count());
            Assert.Equal(all.Count, all.Select(e => e.Name).Distinct().Count());

            foreach (var emoji in all)
            {
                Assert.False(string.IsNullOrWhiteSpace(emoji.Name), emoji.Text);
                Assert.False(string.IsNullOrWhiteSpace(emoji.Group), emoji.Name);
                Assert.False(string.IsNullOrWhiteSpace(emoji.Subgroup), emoji.Name);
                Assert.Matches(@"^\d+\.\d+$", emoji.EmojiVersion);
                Assert.Equal(emoji.Text, string.Concat(emoji.CodePoints.Select(char.ConvertFromUtf32)));

                // every code point of an emoji is a character with a name
                Assert.All(emoji.CodePoints, c => Assert.True(UnicodeDatabase.GetName(c) != null, $"{emoji.Name}: U+{c:X4}"));
            }

            // The keywords file is of the same version as the list of emoji if nearly every emoji that
            // is not a flag has keywords. The emoji without them are families, hair styles and directions.
            var withoutKeywords = all.Where(e => e.Keywords.Count == 0 && e.Group != "Flags" && !e.HasSkinTone).ToArray();
            Assert.True(withoutKeywords.Length < 100, string.Join(", ", withoutKeywords.Select(e => e.Name)));
        }
    }

    public class UnicodeProcessorTests
    {
        private static readonly Unicode processor = new Unicode();

        [Theory]
        [InlineData("U+0041", "LATIN CAPITAL LETTER A")]
        [InlineData("U+4E00", "CJK UNIFIED IDEOGRAPH-4E00")]
        [InlineData("U+1FAE9", "FACE WITH BAGS UNDER EYES")]
        [InlineData("face with bags under eyes", "FACE WITH BAGS UNDER EYES")]
        // The low 16 bits of U+1D800 are the surrogate D800.
        [InlineData("U+1D800", "SIGNWRITING HAND-FIST INDEX")]
        [InlineData("signwriting hand-fist index", "SIGNWRITING HAND-FIST INDEX")]
        public void QueryReturnsName(string query, string expectedName)
        {
            var nodes = GetNodes(query);
            Assert.Contains(nodes, n => n.Style == NodeStyles.MainAnswer && n.Text == expectedName);
        }

        [Theory]
        [InlineData("U+0041", "A")]
        [InlineData("U+1D800", "\U0001D800")]
        // Combining marks are displayed on a dotted circle.
        [InlineData("U+0301", "\u25CC\u0301")]
        [InlineData("U+20DD", "\u25CC\u20DD")]
        public void QueryReturnsCharacterSample(string query, string expectedSample)
        {
            var nodes = GetNodes(query);
            Assert.Contains(nodes, n => n.Style == NodeStyles.CharSample && n.Text == expectedSample);
        }

        [Fact]
        public void PrivateUseCodePointHasNoName()
        {
            var nodes = GetNodes("U+E000");
            Assert.DoesNotContain(nodes, n => n.Style == NodeStyles.MainAnswer && n.Text != "\uE000");
            Assert.Contains(nodes, n => n.Text == "Private Use Area" && n.SearchLink == "Private Use Area");
        }

        [Fact]
        public void PrivateUseCodePointsAreNotInSearchIndex()
        {
            Assert.Null(processor.GetResult(new Query("private use-e000")));
        }

        [Fact]
        public void CodePointWithoutBlockHasNoSearchLink()
        {
            var nodes = GetNodes("U+2FE0");
            Assert.Contains(nodes, n => n.Text == UnicodeDatabase.NoBlock && n.SearchLink == null);
        }

        [Theory]
        [InlineData("U+0009", "09")]
        [InlineData("U+0041", "41")]
        [InlineData("U+1F352", "F0 9F 8D 92")]
        public void Utf8BytesHaveTwoDigits(string query, string expectedBytes)
        {
            var nodes = GetNodes(query);
            Assert.Contains(nodes, n => n.Kind == NodeKinds.Cell && n.Text == expectedBytes);
        }

        [Fact]
        public void BlockNameListsAllCodePointsOfBlock()
        {
            var nodes = GetNodes("Basic Latin");
            Assert.Equal(128, nodes.Count(n => n.Style == NodeStyles.Card));
        }

        private const string Lime = "\U0001F34B\u200D\U0001F7E9";

        [Fact]
        public void EmojiOfSeveralCodePointsIsFoundByName()
        {
            // the emoji whose name is the query is before the character that has the word in its name
            Assert.Equal(new[] { "lime", "ALCHEMICAL SYMBOL FOR QUICK LIME" }, GetNames("lime"));

            var nodes = GetNodes("lime");
            var card = nodes.First(n => n.Style == NodeStyles.Card);
            Assert.Equal("Emoji", card.Text);
            Assert.Contains(nodes, n => n.Style == NodeStyles.CharSample && n.Text == Lime);

            // a click on the code points displays each of them
            Assert.Contains(nodes, n => n.Text == "U+1F34B U+200D U+1F7E9" && n.SearchLink == Lime);
            Assert.Contains(nodes, n => n.Text == "Food & Drink, food-fruit" && n.SearchLink == "emoji food-fruit");
            Assert.Contains(nodes, n => n.Text == "Emoji 15.1");
            Assert.Contains(nodes, n => n.Style == NodeStyles.Keywords && n.Text.StartsWith("Keywords: ") && n.Text.Contains("citrus"));
        }

        [Theory]
        [InlineData("phoenix", "phoenix", "BIRD", "ZERO WIDTH JOINER", "FIRE")]
        [InlineData("polar bear", "polar bear", "BEAR FACE", "ZERO WIDTH JOINER", "SNOWFLAKE", "VARIATION SELECTOR-16")]
        [InlineData("flag ukraine", "flag: Ukraine", "REGIONAL INDICATOR SYMBOL LETTER U", "REGIONAL INDICATOR SYMBOL LETTER A")]
        [InlineData("Ukraine", "flag: Ukraine", "REGIONAL INDICATOR SYMBOL LETTER U", "REGIONAL INDICATOR SYMBOL LETTER A")]
        [InlineData("keycap 5", "keycap: 5", "DIGIT FIVE", "VARIATION SELECTOR-16", "COMBINING ENCLOSING KEYCAP")]
        // the emoji itself
        [InlineData(Lime, "lime", "LEMON", "ZERO WIDTH JOINER", "LARGE GREEN SQUARE")]
        [InlineData(" " + Lime + " ", "lime", "LEMON", "ZERO WIDTH JOINER", "LARGE GREEN SQUARE")]
        // a keycap starts with a digit
        [InlineData("1\uFE0F\u20E3", "keycap: 1", "DIGIT ONE", "VARIATION SELECTOR-16", "COMBINING ENCLOSING KEYCAP")]
        // without the variation selector
        [InlineData("1\u20E3", "keycap: 1", "DIGIT ONE", "COMBINING ENCLOSING KEYCAP")]
        [InlineData("\u2764\uFE0F", "red heart", "HEAVY BLACK HEART", "VARIATION SELECTOR-16")]
        public void OnlyEmojiThatIsFoundIsDisplayedWithItsCodePoints(string query, params string[] expectedNames)
        {
            Assert.Equal(expectedNames, GetNames(query));
        }

        [Fact]
        public void EmojiOfSeveralCodePointsHasEscapeAndUtf8()
        {
            var nodes = GetNodes(Lime);
            Assert.Contains(nodes, n => n.Kind == NodeKinds.Cell && n.Text == "\\U0001F34B\\u200D\\U0001F7E9");
            Assert.Contains(nodes, n => n.Kind == NodeKinds.Cell && n.Text == "F0 9F 8D 8B E2 80 8D F0 9F 9F A9");
            Assert.Contains(nodes, n => n.Kind == NodeKinds.Cell && n.Text == "U+1F34B U+200D U+1F7E9" && n.SearchLink == null);
        }

        [Theory]
        [InlineData("U+2764", "\u2764\uFE0F red heart", "Smileys & Emotion, heart", "emoji heart", "love")]
        [InlineData("\u2764", "\u2764\uFE0F red heart", "Smileys & Emotion, heart", "emoji heart", "love")]
        [InlineData("U+1F352", "cherries", "Food & Drink, food-fruit", "emoji food-fruit", "fruit")]
        [InlineData(" \U0001F602 ", "face with tears of joy", "Smileys & Emotion, face-smiling", "emoji face-smiling", "lol")]
        public void CharacterThatIsEmojiHasEmojiNameGroupAndKeywords(string query, string name, string group, string groupLink, string keyword)
        {
            var nodes = GetNodes(query);
            Assert.Contains(nodes, n => n.Kind == NodeKinds.Cell && n.Text == name);
            Assert.Contains(nodes, n => n.Kind == NodeKinds.Cell && n.Text == group && n.SearchLink == groupLink);
            Assert.Contains(nodes, n => n.Style == NodeStyles.Keywords && n.Text.Split(new[] { ": ", ", " }, StringSplitOptions.None).Contains(keyword));
        }

        [Theory]
        [InlineData("U+0041")]
        [InlineData("U+200D")]
        [InlineData("U+1F1FA")]
        public void CharacterThatIsNotEmojiHasNoEmojiName(string query)
        {
            var nodes = GetNodes(query);
            Assert.DoesNotContain(nodes, n => n.Text == "Emoji:" || n.Text == "Group:" || n.Style == NodeStyles.Keywords);
        }

        [Fact]
        public void EmojiIsFoundByKeyword()
        {
            // "lol" is a keyword of the face, and the start of a word of the names of the other two
            var names = GetNames("lol").ToList();
            int face = names.IndexOf("FACE WITH TEARS OF JOY");
            Assert.True(face >= 0);
            Assert.True(face < names.IndexOf("LOLLIPOP"));
            Assert.True(face < names.IndexOf("SHAVIAN LETTER LOLL"));

            names = GetNames("citrus").ToList();
            Assert.Contains("LEMON", names);
            Assert.Contains("TANGERINE", names);
            Assert.Contains("lime", names);

            // a character is listed once: by its name and by the name of the emoji
            names = GetNames("red heart").ToList();
            Assert.Equal("HEAVY BLACK HEART", names[0]);
            Assert.Single(names, "HEAVY BLACK HEART");
        }

        [Fact]
        public void EmojiPrefixListsGroups()
        {
            var nodes = GetNodes("emoji");
            Assert.Contains(nodes, n => n.Style == NodeStyles.MainAnswer && n.Text == "Emoji " + EmojiDatabase.Version);
            Assert.Contains(nodes, n => n.Text == "Food & Drink" && n.SearchLink == "emoji Food & Drink");
            Assert.Contains(nodes, n => n.Text == "food-fruit" && n.SearchLink == "emoji food-fruit");
            Assert.Contains(nodes, n => n.Text == "sky & weather" && n.SearchLink == "emoji sky & weather");
            Assert.Equal(EmojiDatabase.Groups.Count, nodes.Count(n => n.Kind == NodeKinds.Row));

            Assert.Equal(nodes.Count, GetNodes(" EMOJI ").Count);
        }

        [Theory]
        [InlineData("emoji food-fruit", "food-fruit")]
        [InlineData("emoji Food & Drink", "Food & Drink")]
        [InlineData("Emoji food fruit", "food-fruit")]
        [InlineData("emoji sky & weather", "sky & weather")]
        [InlineData("emoji person-role", "person-role")]
        public void EmojiPrefixListsEmojiOfGroup(string query, string group)
        {
            var expected = EmojiDatabase.FindGroup(group).Where(e => !e.HasSkinTone).ToArray();
            var nodes = GetNodes(query);

            Assert.Equal(expected.Length, nodes.Count(n => n.Style == NodeStyles.Card));
            Assert.Equal(
                expected.Select(e => e.Text.Replace("\uFE0F", "")),
                nodes.Where(n => n.Style == NodeStyles.CharSample).Select(n => n.Text.Replace("\uFE0F", "")));
        }

        [Fact]
        public void EmojiPrefixFindsEmojiOnly()
        {
            var names = GetNames("emoji lol");
            Assert.Contains("FACE WITH TEARS OF JOY", names);
            Assert.Contains("LOLLIPOP", names);
            Assert.DoesNotContain("SHAVIAN LETTER LOLL", names);

            Assert.Equal(new[] { "lime", "LEMON", "ZERO WIDTH JOINER", "LARGE GREEN SQUARE" }, GetNames("emoji lime"));
            Assert.Equal("CHERRIES", GetNames("emoji cherries")[0]);
            Assert.Null(processor.GetResult(new Query("emoji xyzzy")));
        }

        [Theory]
        [InlineData("astronaut", 3)]
        // dark and medium-dark, for the astronaut, the man and the woman
        [InlineData("astronaut dark", 6)]
        public void SkinTonesAreListedOnlyWhenNothingElseIsFound(string query, int expectedCount)
        {
            var nodes = GetNodes(query);
            Assert.Equal(expectedCount, nodes.Count(n => n.Style == NodeStyles.Card));
        }

        [Theory]
        [InlineData("color")]
        [InlineData("guid")]
        // pinyin, and also the start of the keywords "woman" and "shirt"
        [InlineData("wo shi")]
        [InlineData("xyzzy")]
        public void QueryWithoutResult(string query)
        {
            Assert.Null(processor.GetResult(new Query(query)));
        }

        /// <summary>
        /// The names of the characters and of the emoji of a result, in the order of the result.
        /// </summary>
        private static string[] GetNames(string query)
        {
            return GetNodes(query).Where(n => n.Style == NodeStyles.MainAnswer).Select(n => n.Text).ToArray();
        }

        private static IReadOnlyList<Node> GetNodes(string query)
        {
            var result = processor.GetResult(new Query(query));
            Assert.NotNull(result);

            var nodes = new List<Node>();
            Collect(result, nodes);
            return nodes;
        }

        private static void Collect(object item, List<Node> nodes)
        {
            if (item is Node node)
            {
                nodes.Add(node);
                if (node.List != null)
                {
                    foreach (var child in node.List)
                    {
                        Collect(child, nodes);
                    }
                }
            }
            else if (item is IEnumerable<object> list)
            {
                foreach (var child in list)
                {
                    Collect(child, nodes);
                }
            }
        }
    }
}
