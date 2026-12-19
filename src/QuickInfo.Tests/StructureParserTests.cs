using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using Xunit;

namespace QuickInfo.Tests
{
    public class StructureParserTests
    {
        private static Double ParseDouble(string input)
        {
            return StructureParser.TryGetStructure<Double>(StructureParser.Parse(input));
        }

        [Theory]
        [InlineData("3000000000", 3000000000d)]
        [InlineData("-3000000000", -3000000000d)]
        [InlineData("123456789012345678901234567890", 1.2345678901234568E+29)]
        public void IntegerOutsideInt32RangeConvertsToDouble(string input, double expected)
        {
            Assert.Equal(expected, ParseDouble(input).Value);
        }

        [Theory]
        [InlineData("3000000000 km")]
        [InlineData("1700000000000 ms")]
        [InlineData("1a2b3c4d5e6f")]
        [InlineData("5000000000 3000000000")]
        [InlineData("1 2 3000000000")]
        public void QueryWithLargeIntegerDoesNotThrow(string input)
        {
            var engine = new Engine();
            engine.GetResults(new Query(input)).ToArray();
        }

        [Theory]
        [InlineData("1e3", 1000d)]
        [InlineData("2E-2", 0.02d)]
        public void ScientificNotationIsNotReadAsHex(string input, double expected)
        {
            Assert.Equal(expected, ParseDouble(input).Value);
        }

        [Theory]
        [InlineData("F0", 240d)]
        [InlineData("a", 10d)]
        [InlineData("0xFFFFFFFF", 4294967295d)]
        public void HexIntegerConvertsToNonNegativeDouble(string input, double expected)
        {
            Assert.Equal(expected, ParseDouble(input).Value);
        }

        [Theory]
        [InlineData("0x42A")]
        [InlineData("0X42A")]
        [InlineData("0x42a")]
        public void HexPrefixIsCaseInsensitive(string input)
        {
            var integer = Integer.TryParseInteger(input);
            Assert.NotNull(integer);
            Assert.Equal(IntegerKind.Hexadecimal, integer.Kind);
            Assert.Equal(0x42A, (int)integer.Value);
        }

        public static IEnumerable<object[]> InputsWithManyWaysToSplit()
        {
            // "m" and "mm" are both unit names, so every suffix can be split in two ways.
            yield return new object[] { new string('m', 60) };
            yield return new object[] { "h" + new string('m', 60) };
            yield return new object[] { string.Concat(Enumerable.Repeat("km", 40)) };
            yield return new object[] { string.Join(" ", Enumerable.Repeat("ms", 40)) };
            yield return new object[] { string.Concat(Enumerable.Repeat("kilometers", 20)) };
            yield return new object[] { string.Concat(Enumerable.Repeat("#a(", 40)) + "1" + new string(')', 40) };
            yield return new object[] { string.Join("+", Enumerable.Repeat("#1", 40)) };
            // Deep recursion: one level for each letter.
            yield return new object[] { new string('s', 20000) };
            yield return new object[] { string.Join("+", Enumerable.Repeat("1", 5000)) };
        }

        [Theory]
        [MemberData(nameof(InputsWithManyWaysToSplit))]
        public void ParsingTimeIsBounded(string input)
        {
            // On failure the parse does not finish, so it is run on a background thread.
            // The small stack is the size of an IIS worker thread.
            var thread = new Thread(() => StructureParser.Parse(input), maxStackSize: 256 * 1024)
            {
                IsBackground = true
            };
            thread.Start();
            Assert.True(thread.Join(TimeSpan.FromSeconds(20)), "Parsing did not finish in 20 seconds.");
        }

        [Fact]
        public void EachRandomNumberIsGeneratedSeparately()
        {
            // The parse results of equal substrings are reused, except for random numbers.
            for (int attempt = 0; attempt < 50; attempt++)
            {
                var invocation = StructureParser.TryGetStructure<Invocation>(StructureParser.Parse("rgb(rnd*255, rnd*255, rnd*255)"));
                var list = StructureParser.TryGetStructure<SeparatedList>(invocation.ArgumentListParsed);
                var values = list.GetStructuresOfType<Integer>().Select(i => i.Value).ToArray();
                Assert.Equal(3, values.Length);
                if (values.Distinct().Count() > 1)
                {
                    return;
                }
            }

            Assert.Fail("The three random numbers were equal in 50 attempts.");
        }

        [Fact]
        public void InfixOperatorParserKeepsNoStateBetweenCalls()
        {
            // One parser instance is shared by all threads.
            var parser = new InfixOperator("+");
            var result = (InfixOperator)parser.TryParse("1 + 2");

            Assert.Equal("1 ", result.LeftString);
            Assert.Equal(" 2", result.RightString);
            Assert.Null(parser.LeftString);
            Assert.Null(parser.RightString);
        }

        [Theory]
        [InlineData("de-DE")]
        [InlineData("fr-FR")]
        [InlineData("en-US")]
        public void NumbersAreParsedAndFormattedWithInvariantCulture(string cultureName)
        {
            var previous = CultureInfo.CurrentCulture;
            CultureInfo.CurrentCulture = new CultureInfo(cultureName);
            try
            {
                var number = ParseDouble("26.2");
                Assert.Equal(26.2, number.Value);
                Assert.Equal("26.2", number.ToString());

                var negative = Integer.TryParseInteger("-5");
                Assert.Equal(-5, (int)negative.Value);
                Assert.Equal("-5", negative.ToString());
            }
            finally
            {
                CultureInfo.CurrentCulture = previous;
            }
        }

        [Theory]
        [InlineData("help")]
        [InlineData("HELP")]
        [InlineData("help ")]
        [InlineData(" ? ")]
        public void HelpQueryIgnoresSurroundingWhitespace(string input)
        {
            Assert.True(new Query(input).IsHelp);
        }

        [Fact]
        public void NullQueryIsEmpty()
        {
            var query = new Query(null);
            Assert.Equal("", query.OriginalInput);
            Assert.Null(query.Structure);
        }

        // The text is given as UTF-16 code units, because the test runner replaces
        // a surrogate without its pair in a string argument with U+FFFD.
        [Theory]
        [InlineData(new[] { 0x61, 0xD83C, 0xDF52, 0x62 }, new[] { 0x61, 0x1F352, 0x62 })]
        [InlineData(new[] { 0xD83D }, new[] { 0xD83D })]
        [InlineData(new[] { 0x61, 0xDC00, 0x62 }, new[] { 0x61, 0xDC00, 0x62 })]
        [InlineData(new[] { 0xD83D, 0x61 }, new[] { 0xD83D, 0x61 })]
        public void EnumerateCodePointsAcceptsLoneSurrogates(int[] codeUnits, int[] expected)
        {
            var text = new string(codeUnits.Select(unit => (char)unit).ToArray());
            Assert.Equal(expected, text.EnumerateCodePoints());
        }
    }
}
