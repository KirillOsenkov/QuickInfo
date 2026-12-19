using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Xunit;

namespace QuickInfo.Tests
{
    public class ProcessorTests
    {
        /// <summary>
        /// Returns the texts of the result joined with "|", or null if the processor has no result.
        /// </summary>
        private static string Get<T>(string query) where T : IProcessor, new()
        {
            return Get(new T(), query);
        }

        private static string Get(IProcessor processor, string query)
        {
            var result = processor.GetResult(new Query(query));
            if (result == null)
            {
                return null;
            }

            var texts = new List<string>();
            Collect(result, texts);
            return string.Join("|", texts);
        }

        private static void Collect(object item, List<string> texts)
        {
            if (item is string text)
            {
                texts.Add(text);
            }
            else if (item is Node node)
            {
                if (node.Text != null)
                {
                    texts.Add(node.Text);
                }

                if (node.List != null)
                {
                    foreach (var child in node.List)
                    {
                        Collect(child, texts);
                    }
                }
            }
            else if (item is IEnumerable<object> list)
            {
                foreach (var child in list)
                {
                    Collect(child, texts);
                }
            }
        }

        [Theory]
        [InlineData("#F00", "RGB(255,0,0)")]
        [InlineData("#ff0000", "RGB(255,0,0)")]
        [InlineData("#80FF0000", "RGB(255,0,0)")]
        public void ColorFromHex(string query, string expected)
        {
            Assert.Contains(expected, Get<Color>(query));
        }

        [Theory]
        [InlineData("# FF")]
        [InlineData("#-12")]
        [InlineData("# 12345")]
        [InlineData("#0x1234")]
        [InlineData("#+12")]
        public void ColorIgnoresTextThatIsNotHexColor(string query)
        {
            Assert.Null(Get<Color>(query));
        }

        [Theory]
        [InlineData("MCMLXVIII", "1968")]
        [InlineData("XIV", "14")]
        [InlineData(" XIV ", "14")]
        [InlineData("14", "XIV")]
        public void RomanNumerals(string query, string expected)
        {
            Assert.Equal(expected, Get<Roman>(query));
        }

        [Theory]
        [InlineData("IM")]
        [InlineData("IIX")]
        [InlineData("VIM")]
        [InlineData("CIVIL")]
        [InlineData("MILD")]
        public void RomanIgnoresTextThatIsNotNumeral(string query)
        {
            Assert.Null(Get<Roman>(query));
        }

        [Theory]
        [InlineData("1", null)]
        [InlineData("2", "Prime number.")]
        [InlineData("3", "Prime number.")]
        [InlineData("4", "Factors: 2 2")]
        [InlineData("5", "Prime number.")]
        [InlineData("2520", "Factors: 2 2 2 3 3 5 7")]
        [InlineData("99999989", "Prime number.")]
        public void Factorization(string query, string expected)
        {
            Assert.Equal(expected, Get<Factor>(query));
        }

        [Theory]
        [InlineData("2 gallons in ml", "7570.82")]
        [InlineData("500 ml in gallons", "0.13")]
        [InlineData("500 ml in pint", "1.05")]
        [InlineData("2 gallons in liters", "7.57")]
        [InlineData("1e3 km", "1000 km = 1000000 m")]
        [InlineData("1e3km", "1000 km = 1000000 m")]
        public void UnitConversion(string query, string expected)
        {
            Assert.Contains(expected, Get<UnitConverter>(query));
        }

        [Theory]
        [InlineData("ffkm")]
        [InlineData("1ekm")]
        public void UnitConversionIgnoresHexNumbers(string query)
        {
            Assert.Null(Get<UnitConverter>(query));
        }

        [Theory]
        [InlineData("26.2 miles", "26.2 miles = 42164.8128 m")]
        [InlineData("98.6 f", "98.6 °F = 37.00 °C")]
        public void UnitConversionUsesInvariantCulture(string query, string expected)
        {
            var previous = CultureInfo.CurrentCulture;
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");
            try
            {
                Assert.Contains(expected, Get<UnitConverter>(query));
            }
            finally
            {
                CultureInfo.CurrentCulture = previous;
            }
        }

        [Theory]
        [InlineData("183")]
        [InlineData("0xB7")]
        [InlineData("0xb7")]
        [InlineData("B7")]
        public void Win32ErrorCode(string query)
        {
            Assert.Contains("ERROR_ALREADY_EXISTS", Get<Win32Error>(query));
        }

        [Theory]
        [InlineData("F0 9F 8D 92", "Sum:|686|", "Sorted:|141, 146, 159, 240|")]
        [InlineData("a b c", "Sum:|33|", "Hex to decimal:|10, 11, 12")]
        [InlineData("1e3 2e3", "Sum:|3000|", "Sorted:|1000, 2000|")]
        [InlineData("5000000000 3000000000", "Sum:|8000000000|", "Decimal to hex:|12A05F200, B2D05E00")]
        [InlineData("255 256", "Sum:|511|", "Decimal to hex:|FF, 100")]
        [InlineData("1.5 2.5", "Sum:|4|", "Sorted:|1.5, 2.5")]
        public void NumberListStatistics(string query, string expected1, string expected2)
        {
            var result = Get<NumberList>(query);
            Assert.Contains(expected1, result);
            Assert.Contains(expected2, result);
        }

        [Fact]
        public void NumberListHasNoHexRowForNumbersThatAreNotHex()
        {
            // "-2" has no reading as hex digits.
            Assert.DoesNotContain("Hex to decimal", Get<NumberList>("3 19 4 -2 7 7 1"));
        }

        [Fact]
        public void NumberListUsesInvariantCulture()
        {
            var previous = CultureInfo.CurrentCulture;
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");
            try
            {
                Assert.Contains("Average:|2.5|", Get<NumberList>("1.5 3.5"));
            }
            finally
            {
                CultureInfo.CurrentCulture = previous;
            }
        }

        [Theory]
        [InlineData("255", "255 = 0xFF")]
        [InlineData("128", "128 = 0x80")]
        [InlineData("-255", "-255 = 0xFFFFFF01")]
        [InlineData("-1", "-1 = 0xFFFFFFFF")]
        [InlineData("4294967296", "4294967296 = 0x100000000")]
        [InlineData("0x42a", "0x42A = 1066")]
        [InlineData("0xff", "0xFF = -1|0x0FF = 255")]
        [InlineData("0xFFFF", "0xFFFF = -1|0x0FFFF = 65535")]
        [InlineData("0X0FFFF", "0x0FFFF = 65535")]
        public void HexConversion(string query, string expected)
        {
            Assert.Equal(expected, Get<Hex>(query));
        }

        [Theory]
        [InlineData("425", "Bellevue, WA")]
        [InlineData(" 425 ", "Bellevue, WA")]
        [InlineData("Seattle", "206")]
        [InlineData("seattle", "206")]
        [InlineData("Seattle, WA", "206")]
        [InlineData("Philadelphia", "215, 267, 445")]
        public void AreaCode(string query, string expected)
        {
            Assert.Equal(expected, Get<AreaCodes>(query));
        }

        [Theory]
        [InlineData("smile")]
        [InlineData("Smile")]
        [InlineData("Emoticons")]
        [InlineData(" emoticons ")]
        public void EmoticonListTriggerIsCaseInsensitive(string query)
        {
            Assert.StartsWith("Emoticons:", Get<Emoticons>(query));
        }

        [Fact]
        public void EmDashEmoticonIsEmDash()
        {
            Assert.Equal("\u2014", Get<Emoticons>("emdash"));
        }

        [Fact]
        public void QueryWithSurroundingWhitespace()
        {
            Assert.NotNull(Get<Ascii>(" ascii "));
            Assert.NotNull(Get<RandomGuid>(" guid "));
            Assert.NotNull(Get<Misc>(" about "));
            Assert.NotNull(Get<HttpStatusCode>(" http "));
        }

        [Theory]
        [InlineData("")]
        [InlineData("  ")]
        public void UnicodeHasNoResultForEmptyQuery(string query)
        {
            Assert.Null(Get<Unicode>(query));
        }

        [Fact]
        public void ChineseAcceptsIdeographOutsideBasicMultilingualPlane()
        {
            // U+20000, CJK Unified Ideographs Extension B, and U+30000, Extension G.
            Assert.Equal("\U00020000", Get<Chinese>("\U00020000"));
            Assert.Equal("\U00030000", Get<Chinese>("\U00030000"));
            Assert.Null(Get<Chinese>("\U0001F352"));
        }

        [Fact]
        public void ChineseHasNoResultForPunctuationOnly()
        {
            Assert.Null(Get<Chinese>("\u3002"));
        }

        [Fact]
        public void MathUsesInvariantCulture()
        {
            var previous = CultureInfo.CurrentCulture;
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");
            try
            {
                Assert.Equal("0.25", Get<Math>("1/4"));
                Assert.Null(Get<Math>("1.5"));
            }
            finally
            {
                CultureInfo.CurrentCulture = previous;
            }
        }

        private static ExchangeRates CreateRates()
        {
            return new ExchangeRates(new Dictionary<string, ExchangeRate>
            {
                ["eur"] = new ExchangeRate { code = "EUR", name = "Euro", rate = 0.9f, inverseRate = 1.1f },
                ["dkk"] = new ExchangeRate { code = "DKK", name = "Danish Krone", rate = 7f, inverseRate = 0.14f },
                ["cad"] = new ExchangeRate { code = "CAD", name = "Canadian Dollar", rate = 1.4f, inverseRate = 0.7f },
                ["ron"] = new ExchangeRate { code = "RON", name = "Romanian New Leu", rate = 4.6f, inverseRate = 0.22f },
                ["kmf"] = new ExchangeRate { code = "KMF", name = "Comoro franc", rate = 450f, inverseRate = 0.002f },
                ["all"] = new ExchangeRate { code = "ALL", name = "Albanian lek", rate = 90f, inverseRate = 0.011f },
                ["kgs"] = new ExchangeRate { code = "KGS", name = "Kyrgyzstan Som", rate = 87f, inverseRate = 0.011f },
            });
        }

        [Theory]
        [InlineData("EUR", "EUR")]
        [InlineData("eur", "EUR")]
        [InlineData("euro", "EUR")]
        [InlineData("RON", "RON")]
        [InlineData("krone", "DKK")]
        [InlineData("Dollar", "CAD")]
        public void CurrencyIsFoundByCodeOrByWordOfName(string text, string expectedCode)
        {
            Assert.Equal(expectedCode, CreateRates().Get(text)?.code);
        }

        [Theory]
        [InlineData("km")]
        [InlineData("miles")]
        [InlineData("lb")]
        [InlineData("kg")]
        [InlineData("NAD")]
        [InlineData("XYZ")]
        [InlineData("an")]
        public void TextThatIsNotCurrencyIsNotFound(string text)
        {
            Assert.Null(CreateRates().Get(text));
        }

        [Theory]
        [InlineData("EUR", "USD", 110)]
        [InlineData("USD", "EUR", 90)]
        [InlineData("XYZ", "EUR", 0)]
        [InlineData("EUR", "XYZ", 0)]
        public void CurrencyConversion(string from, string to, double expected)
        {
            Assert.Equal(expected, Currency.Convert(CreateRates(), from, to, 100), 3);
        }
    }
}
