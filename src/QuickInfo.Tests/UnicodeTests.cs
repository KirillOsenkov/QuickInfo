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
