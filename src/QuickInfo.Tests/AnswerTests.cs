using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Xunit;

namespace QuickInfo.Tests
{
    // the tests of the answers that were added later are in AnswerTests.More.cs
    public partial class AnswerTests
    {
        /// <summary>
        /// Returns the texts of the result joined with "|", or null if the processor has no result.
        /// </summary>
        private static string Get<T>(string query) where T : IProcessor, new()
        {
            return GetTexts(new T().GetResult(new Query(query)));
        }

        private static string GetTexts(object result)
        {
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

        private const string TableFlip = "(╯°□°）╯︵ ┻━┻";

        [Theory]
        [InlineData("disapproval", "ಠ_ಠ")]
        [InlineData("meh", "ಠ_ಠ")]
        [InlineData("tableflip", TableFlip)]
        [InlineData("table flip", TableFlip)]
        [InlineData("Table-Flip", TableFlip)]
        [InlineData("donotwant", "ヽ(｀Д´)ﾉ")]
        [InlineData("shrug", "¯\\_(ツ)_/¯")]
        public void Emoticon(string query, string expected)
        {
            Assert.Equal(expected, Get<Emoticons>(query));
        }

        [Theory]
        [InlineData("GCN", "Grand Canyon National Park Airport")]
        [InlineData("gcm", "Owen Roberts International Airport")]
        [InlineData("PRC", "Prescott Regional Airport")]
        [InlineData("PGA", "Page Municipal Airport")]
        public void AirportByCode(string query, string expected)
        {
            Assert.StartsWith(expected, Get<AirportCodes>(query));
        }

        [Fact]
        public void AirportsAreSortedByCode()
        {
            // An airport is found by its code with a binary search.
            var field = typeof(AirportCodes).GetField("data", BindingFlags.NonPublic | BindingFlags.Static);
            var codes = ((Array)field.GetValue(null)).Cast<object>().Select(a => (string)a.GetType().GetField("Item1").GetValue(a)).ToArray();
            for (int i = 1; i < codes.Length; i++)
            {
                Assert.True(string.CompareOrdinal(codes[i - 1], codes[i]) < 0, $"{codes[i - 1]} is before {codes[i]}");
            }
        }

        [Theory]
        [InlineData("10 km/s in km/h", "10 km/s = 36000 km/h")]
        [InlineData("1 mi/s in mph", "1 mi/s = 3600 mph")]
        [InlineData("36000 km/h in km/s", "36000 km/h = 10 km/s")]
        [InlineData("10 km/s in mph", "10 km/s = 22369.362920544 mph")]
        [InlineData("10 km/s in m/s", "10 km/s = 10000 m/s")]
        [InlineData("10 m/s", "10 m/s = 36 km/h|10 m/s = 22.369362920544 mph")]
        [InlineData("3 tsp in tbsp", "3 tsp = 1 tbsp")]
        [InlineData("2 tbsp in fl.oz", "2 tbsp = 1 fl oz")]
        [InlineData("1 cup in fl.oz", "1 cup = 8 fl oz")]
        [InlineData("1 pint in cups", "1 pint = 2 cups")]
        [InlineData("1 quart in cups", "1 quart = 4 cups")]
        [InlineData("1 gallon in quarts", "1 gallon = 4 quarts")]
        [InlineData("4 quarts in gallons", "4 quarts = 1 gallon")]
        [InlineData("1 gallon in cups", "1 gallon = 16 cups")]
        [InlineData("2 gallons in cups", "2 gallons = 32 cups")]
        [InlineData("1 gallon in tsp", "1 gallon = 768 tsp")]
        [InlineData("1 gallon in liters", "1 gallon = 3.785411784 l")]
        [InlineData("5 ft 3 in", "63 in = 1.6002 m")]
        [InlineData("75 f in k", "75 °F = 297.04 K")]
        [InlineData("75°F in c", "75 °F = 23.89 °C")]
        [InlineData("1 mile in km", "1 mile = 1.609344 km")]
        [InlineData("90 min in hours", "90 min = 1.5 h")]
        [InlineData("500 g in lb", "500 g = 1.1023113109244 lb")]
        [InlineData("14 days in weeks", "14 days = 2 weeks")]
        [InlineData("7 days in weeks", "7 days = 1 week")]
        public void UnitConversion(string query, string expected)
        {
            Assert.Equal(expected, Get<UnitConverter>(query));
        }

        [Theory]
        [InlineData("1 km + 500 m", "1.5 km = 1500 m")]
        [InlineData("500 m + 1 km", "1500 m = ")]
        [InlineData("1 km + 500 m + 20 cm", "1.5002 km = 1500.2 m")]
        [InlineData("2 cups + 3 tbsp", "2.1875 cups = ")]
        [InlineData("1 h + 30 min", "1.5 h = ")]
        [InlineData("5 km + 3 km", "8 km = 8000 m")]
        // feet and inches are added to inches, as a height is written
        [InlineData("8'+5\"", "101 in = ")]
        [InlineData("5 ft + 3 in", "63 in = 1.6002 m")]
        public void SumOfValuesWithUnits(string query, string expected)
        {
            Assert.StartsWith(expected, Get<UnitConverter>(query));
        }

        [Theory]
        [InlineData("1 km + 500 kg")]
        [InlineData("1 km + 500")]
        [InlineData("1 km + ")]
        public void ValuesThatCannotBeAdded(string query)
        {
            Assert.Null(Get<UnitConverter>(query));
        }

        [Theory]
        [InlineData("100 ml in oz", "100 ml = 3.3814022701843 fl oz")]
        [InlineData("100ml in oz", "100 ml = 3.3814022701843 fl oz")]
        [InlineData("1 cup in oz", "1 cup = 8 fl oz")]
        [InlineData("8 oz in ml", "8 fl oz = 236.5882365 ml")]
        [InlineData("8 oz in cups", "8 fl oz = 1 cup")]
        [InlineData("8 oz in grams", "8 oz = 226.796185 g")]
        public void OunceIsFluidOunceWhenOtherUnitIsVolume(string query, string expected)
        {
            Assert.Equal(expected, Get<UnitConverter>(query));
        }

        [Fact]
        public void UnitAloneIsNotConvertedToEveryUnit()
        {
            Assert.DoesNotContain("mi/s", Get<UnitConverter>("60 mph"));
            Assert.DoesNotContain("km/s", Get<UnitConverter>("100 km/h"));
        }

        [Theory]
        [InlineData("10 km in kg")]
        [InlineData("10 km/s in liters")]
        [InlineData("5 tsp in miles")]
        public void UnitsOfDifferentKindsAreNotConverted(string query)
        {
            Assert.Null(Get<UnitConverter>(query));
        }

        private static ExchangeRates CreateRates()
        {
            return new ExchangeRates(new Dictionary<string, ExchangeRate>
            {
                ["eur"] = new ExchangeRate { code = "EUR", name = "Euro", rate = 0.9f, inverseRate = 1.1f },
                ["pkr"] = new ExchangeRate { code = "PKR", name = "Pakistani Rupee", rate = 280f, inverseRate = 0.0036f },
                ["inr"] = new ExchangeRate { code = "INR", name = "Indian Rupee", rate = 80f, inverseRate = 0.0125f },
                ["aed"] = new ExchangeRate { code = "AED", name = "U.A.E Dirham", rate = 3.67f, inverseRate = 0.2725f },
                ["zar"] = new ExchangeRate { code = "ZAR", name = "South African Rand", rate = 18f, inverseRate = 0.055f },
            });
        }

        [Theory]
        [InlineData("952 AED in USD", 952, "AED", "USD")]
        [InlineData("AED 952 in USD", 952, "AED", "USD")]
        [InlineData("aed 952.5 to usd", 952.5, "aed", "usd")]
        [InlineData("100 rupees in usd", 100, "rupees", "usd")]
        public void CurrencyQueryHasNumberBeforeOrAfterCurrency(string query, double value, string from, string to)
        {
            Assert.True(Currency.TryParse(query, out double actualValue, out string actualFrom, out string actualTo));
            Assert.Equal(value, actualValue);
            Assert.Equal(from, actualFrom);
            Assert.Equal(to, actualTo);
        }

        [Theory]
        [InlineData("AED USD in 952")]
        [InlineData("952 AED USD")]
        [InlineData("952 AED of USD")]
        [InlineData("5 miles in km")]
        [InlineData("AED 952 in US")]
        public void TextThatIsNotCurrencyQuery(string query)
        {
            Assert.False(Currency.TryParse(query, out _, out _, out _));
        }

        [Theory]
        [InlineData("rupees", "INR")]
        [InlineData("rupee", "INR")]
        [InlineData("Rupees", "INR")]
        [InlineData("euros", "EUR")]
        [InlineData("dirhams", "AED")]
        [InlineData("rands", "ZAR")]
        public void CurrencyIsFoundByPluralOrCommonName(string text, string expectedCode)
        {
            Assert.Equal(expectedCode, CreateRates().Get(text)?.code);
        }

        [Theory]
        [InlineData(952, "AED", "USD", "952 AED = 259.42 USD")]
        [InlineData(100, "rupees", "usd", "100 INR = 1.25 USD")]
        [InlineData(100, "rupees", "dollars", "100 INR = 1.25 USD")]
        [InlineData(10, "dollars", "euros", "10 USD = 9.00 EUR")]
        public void CurrencyResultHasCodes(double value, string from, string to, string expected)
        {
            Assert.Equal(expected, GetTexts(Currency.GetResult(CreateRates(), value, from, to)));
        }

        [Fact]
        public void CurrencyHasNoResultForUnknownCurrency()
        {
            Assert.Null(Currency.GetResult(CreateRates(), 30, "ounces", "grams"));
        }

        [Theory]
        [InlineData("0b1010", "0b1010 = 10|10 = 0xA")]
        [InlineData("0B11111111", "0b11111111 = 255|255 = 0xFF")]
        public void BinaryNumber(string query, string expected)
        {
            Assert.Equal(expected, Get<Hex>(query));
            Assert.Equal(IntegerKind.Binary, Integer.TryParseInteger(query).Kind);
        }

        [Theory]
        [InlineData("0b12")]
        [InlineData("0b")]
        [InlineData("b101")]
        public void HexNumberThatStartsLikeBinaryNumber(string query)
        {
            Assert.NotEqual(IntegerKind.Binary, Integer.TryParseInteger(query)?.Kind);
        }

        [Theory]
        [InlineData("2^64", "18446744073709551616")]
        [InlineData("2^64 + 1", "18446744073709551617")]
        [InlineData("(((((365) * 4 + 1) * 25 - 1) * 4 + 1) * 25 - 366) * (10000 * 1000 * 60 * 60 * 24) - 1", "3155378975999999999")]
        [InlineData("1 << 4", "16")]
        [InlineData("1<<64", "18446744073709551616")]
        [InlineData("256 >> 4", "16")]
        [InlineData("1 + 2 << 3", "24")]
        [InlineData("20!", "2432902008176640000")]
        [InlineData("10 % 3", "1")]
        // a result of an expression with a hex or a binary number is displayed in that form as well
        [InlineData("0x10 + 1", "17 = 0x11")]
        [InlineData("0b101 * 2", "10 = 0b1010")]
        [InlineData("0xFF00 & 0x0FF0", "3840 = 0xF00")]
        [InlineData("0xFF00 and 0x0FF0", "3840 = 0xF00")]
        [InlineData("0xF0 | 0x0F", "255 = 0xFF")]
        [InlineData("0xF0 or 0x0F", "255 = 0xFF")]
        [InlineData("0xFF xor 0x0F", "240 = 0xF0")]
        [InlineData("~0", "-1")]
        [InlineData("not 0xFF", "-256 = 0xFFFFFF00")]
        [InlineData("12 & 10", "8")]
        [InlineData("12 or 3", "15")]
        [InlineData("6 xor 3", "5")]
        [InlineData("1 | 2 & 3", "3")]
        [InlineData("1 << 4 | 1", "17")]
        [InlineData("0b1100 and 0b1010", "8 = 0b1000")]
        [InlineData("0.1 + 0.2", "0.3")]
        [InlineData("1/4", "0.25")]
        [InlineData("2^-2", "0.25")]
        [InlineData("1.5 * 2", "3")]
        [InlineData("1e3", "1000")]
        [InlineData("1.5e-3", "0.0015")]
        [InlineData("-2^2", "4")]
        [InlineData("2^3^2", "512")]
        [InlineData("6/2/3", "1")]
        [InlineData("1 - -1", "2")]
        [InlineData("(2 + 3) * 4", "20")]
        public void ExactArithmetic(string query, string expected)
        {
            Assert.Equal(expected, Get<Math>(query));
        }

        [Theory]
        // a result of doubles is displayed with 15 digits: the 16th and 17th digit are not exact
        [InlineData("1/3", "0.333333333333333")]
        [InlineData("2 ^ 0.5", "1.4142135623731")]
        [InlineData("sqrt(16)", "4")]
        [InlineData("sqrt(2)^2", "2")]
        [InlineData("pi", "3.14159265358979")]
        public void ArithmeticWithoutExactResultIsCalculatedWithDoubles(string query, string expected)
        {
            Assert.Equal(expected, Get<Math>(query));
        }

        [Theory]
        [InlineData("42")]
        [InlineData("12345678901234567890")]
        [InlineData("2026-12-25")]
        [InlineData("2026-12-25 - 2026-12-18")]
        [InlineData("5 km")]
        [InlineData("1 <<")]
        [InlineData("1 << -1")]
        [InlineData("15% of 80")]
        [InlineData("1.5 & 1")]
        [InlineData("1 && 2")]
        [InlineData("black and white")]
        // too large for a double, and not a number
        [InlineData("9^9^9")]
        [InlineData("1/0")]
        [InlineData("0/0")]
        public void TextThatIsNotArithmetic(string query)
        {
            Assert.Null(Get<Math>(query));
        }

        [Theory]
        [InlineData("9^9^9")]
        [InlineData("2^100000")]
        [InlineData("1 << 100000")]
        [InlineData("100000!")]
        [InlineData("1e9999")]
        [InlineData("((((((((((((((((((((((((((((((((((((((((((((((((((((((((((((((((((((((1")]
        [InlineData("----------------------------------------------------------------------1")]
        public void ExactArithmeticHasNoResultThatIsTooLarge(string query)
        {
            Assert.Null(Math.EvaluateExact(query));
        }

        [Theory]
        [InlineData("1000000007", "Prime number.")]
        [InlineData("18446744073709551557", "Prime number.")]
        [InlineData("18446744073709551615", "Factors: 3 5 17 257 641 65537 6700417")]
        [InlineData("600851475143", "Factors: 71 839 1471 6857")]
        [InlineData("1000036000099", "Factors: 1000003 1000033")]
        [InlineData("4294967296", "Factors: 2 2 2 2 2 2 2 2 2 2 2 2 2 2 2 2 2 2 2 2 2 2 2 2 2 2 2 2 2 2 2 2")]
        // the square of a prime number, and a number that passes the Miller-Rabin test with the bases 2, 3, 5 and 7
        [InlineData("1018081", "Factors: 1009 1009")]
        [InlineData("1000006000009", "Factors: 1000003 1000003")]
        [InlineData("3215031751", "Factors: 151 751 28351")]
        [InlineData("18446744073709551616", null)]
        [InlineData("0", null)]
        public void FactorizationOfLargeNumbers(string query, string expected)
        {
            Assert.Equal(expected, Get<Factor>(query));
        }

        [Fact]
        public void PrimalityTestAgreesWithDivision()
        {
            for (ulong number = 0; number < 5000; number++)
            {
                bool isPrime = number >= 2;
                for (ulong divisor = 2; divisor * divisor <= number; divisor++)
                {
                    if (number % divisor == 0)
                    {
                        isPrime = false;
                        break;
                    }
                }

                Assert.Equal(isPrime, Factor.IsPrime(number));

                if (number >= 2)
                {
                    var factors = Factor.GetFactors(number);
                    Assert.Equal(number, factors.Aggregate(1UL, (product, factor) => product * factor));
                    Assert.All(factors, factor => Assert.True(Factor.IsPrime(factor)));
                }
            }
        }

        [Theory]
        [InlineData("2/16", "²⁄₁₆|⅛")]
        [InlineData("1/16", "¹⁄₁₆")]
        [InlineData("1 / 16", "¹⁄₁₆")]
        [InlineData("1/8", "⅛")]
        [InlineData("0.125", "⅛")]
        [InlineData("2 + 1/5", "2⅕|¹¹⁄₅")]
        [InlineData("2 + 1/7 + 1/7", "2²⁄₇|¹⁶⁄₇")]
        [InlineData("11/5", "¹¹⁄₅|2⅕")]
        [InlineData("4/2", "⁴⁄₂|2")]
        [InlineData("-0.5", "-½")]
        [InlineData("0.3333", "³³³³⁄₁₀₀₀₀|≈ ⅓")]
        [InlineData("0.6667", "⁶⁶⁶⁷⁄₁₀₀₀₀|≈ ⅔")]
        [InlineData("3.1416", "3¹⁷⁷⁄₁₂₅₀|³⁹²⁷⁄₁₂₅₀|≈ 3¹⁶⁄₁₁₃")]
        [InlineData("0.3", "³⁄₁₀")]
        public void FractionInUnicodeCharacters(string query, string expected)
        {
            Assert.Equal(expected, Get<Fraction>(query));
        }

        [Theory]
        [InlineData("5")]
        [InlineData("1+1")]
        [InlineData("1.0")]
        [InlineData("1e3")]
        [InlineData("1/0")]
        [InlineData("abc")]
        [InlineData("192.168.1.0/24")]
        [InlineData("1/3 km")]
        public void TextThatIsNotFraction(string query)
        {
            Assert.Null(Get<Fraction>(query));
        }

        [Theory]
        [InlineData("15% of 80", "15% of 80 = 12")]
        [InlineData("15 % of 80", "15% of 80 = 12")]
        [InlineData("What is 15 percent of 80?", "15% of 80 = 12")]
        [InlineData("7.5% of 1200", "7.5% of 1200 = 90")]
        [InlineData("20 is what % of 50", "20 = 40% of 50")]
        [InlineData("20 is what percent of 50?", "20 = 40% of 50")]
        [InlineData("1 is what % of 3", "1 = 33.3333333333% of 3")]
        [InlineData("80 + 15%", "80 + 15% = 92")]
        [InlineData("80 - 15%", "80 - 15% = 68")]
        [InlineData("80 minus 15 percent", "80 - 15% = 68")]
        [InlineData("% change from 50 to 60", "50 to 60 = +20%")]
        [InlineData("percent change from 60 to 45", "60 to 45 = -25%")]
        public void Percentage(string query, string expected)
        {
            Assert.Equal(expected, Get<Percent>(query));
        }

        [Theory]
        [InlineData("15%")]
        [InlineData("80 + 15")]
        [InlineData("5 is what % of 0")]
        [InlineData("% change from 0 to 5")]
        [InlineData("15% of")]
        public void TextThatIsNotPercentage(string query)
        {
            Assert.Null(Get<Percent>(query));
        }

        [Theory]
        [InlineData("md5 hello", "MD5:|5d41402abc4b2a76b9719d911017c592")]
        [InlineData("MD5 hello", "MD5:|5d41402abc4b2a76b9719d911017c592")]
        [InlineData("sha1 hello", "SHA-1:|aaf4c61ddcc5e8a2dabede0f3b482cd9aea9434d")]
        [InlineData("sha256 hello", "SHA-256:|2cf24dba5fb0a30e26e83b2ac5b9e29e1b161e5c1fa7425e73043362938b9824")]
        [InlineData("sha-256 hello", "SHA-256:|2cf24dba5fb0a30e26e83b2ac5b9e29e1b161e5c1fa7425e73043362938b9824")]
        [InlineData("crc32 hello", "CRC-32:|3610a686")]
        [InlineData("crc32 The quick brown fox jumps over the lazy dog", "CRC-32:|414fa339")]
        public void HashOfText(string query, string expected)
        {
            Assert.Equal(expected, Get<Hash>(query));
        }

        [Fact]
        public void AllHashesOfText()
        {
            var result = Get<Hash>("hash hello");
            Assert.Contains("MD5:|5d41402abc4b2a76b9719d911017c592", result);
            Assert.Contains("SHA-1:|aaf4c61ddcc5e8a2dabede0f3b482cd9aea9434d", result);
            Assert.Contains("SHA-512:|9b71d224bd62f3785d96d46ad3ea3d73319bfbc2890caadae2dff72519673ca72323c3d99ba5c11d7c7acc6e14b8c5da0c4663475c2e5c3adef46f73bcdec043", result);
            Assert.Contains("CRC-32:|3610a686", result);
        }

        [Theory]
        [InlineData("md5")]
        [InlineData("md5 ")]
        [InlineData("hello md5")]
        [InlineData("sha3 hello")]
        public void TextThatIsNotHashQuery(string query)
        {
            Assert.Null(Get<Hash>(query));
        }

        [Theory]
        [InlineData("SGVsbG8=", "Base64 decoded:|Hello")]
        [InlineData("SGVsbG8gd29ybGQ=", "Base64 decoded:|Hello world")]
        // without the "=" at the end
        [InlineData("SGVsbG8gd29ybGQ", "Base64 decoded:|Hello world")]
        // the characters "-" and "_" of the URL-safe alphabet in place of "+" and "/"
        [InlineData("8J-NkvCfjYc=", "Base64 decoded:|\U0001F352\U0001F347")]
        [InlineData("8J+NkvCfjYc=", "Base64 decoded:|\U0001F352\U0001F347")]
        [InlineData("YQ==", "Base64 decoded:|a")]
        [InlineData("base64 Hello", "Base64 encoded:|SGVsbG8=")]
        [InlineData("Base64 Hello world", "Base64 encoded:|SGVsbG8gd29ybGQ=")]
        [InlineData("base64 SGVsbG8=", "Base64 encoded:|U0dWc2JHOD0=|Base64 decoded:|Hello")]
        [InlineData("base64 test", "Base64 encoded:|dGVzdA==")]
        public void Base64Text(string query, string expected)
        {
            Assert.Equal(expected, Get<Base64>(query));
        }

        [Theory]
        [InlineData("password")]
        [InlineData("test")]
        [InlineData("Hello123")]
        [InlineData("12345678")]
        [InlineData("deadbeef")]
        [InlineData("QuickInfo")]
        [InlineData("SGVsbG8==")]
        [InlineData("SGVs=G8=")]
        [InlineData("Hello world")]
        [InlineData("base64")]
        public void TextThatIsNotBase64(string query)
        {
            Assert.Null(Get<Base64>(query));
        }

        private const string Token = "eyJhbGciOiJIUzI1NiJ9.eyJzdWIiOiIxMjMiLCJleHAiOjE3MDAwMDAwMDB9.c2ln";

        [Fact]
        public void JsonWebTokenIsDecoded()
        {
            var after = GetTexts(Jwt.GetResult(Token, new DateTimeOffset(2026, 12, 18, 0, 0, 0, TimeSpan.Zero)));
            Assert.Contains("Header|{\n  \"alg\": \"HS256\"\n}|Payload|{\n  \"sub\": \"123\",\n  \"exp\": 1700000000\n}|", after);
            Assert.Contains("\"sub\": \"123\"", after);
            Assert.Contains("Expires:|2023-11-14T22:13:20Z (expired)", after);
            Assert.Contains("The signature is not verified.", after);

            var before = GetTexts(Jwt.GetResult(Token, new DateTimeOffset(2020, 1, 1, 0, 0, 0, TimeSpan.Zero)));
            Assert.Contains("Expires:|2023-11-14T22:13:20Z (not expired)", before);

            Assert.NotNull(Get<Jwt>(Token));
            Assert.NotNull(Get<Jwt>(" " + Token + " "));
        }

        [Theory]
        [InlineData("eyJ.abc.def")]
        [InlineData("a.b.c")]
        [InlineData("eyJhbGciOiJIUzI1NiJ9.eyJzdWIiOiIxMjMiLCJleHAiOjE3MDAwMDAwMDB9")]
        // the payload is the text "hello", which is not a JSON object
        [InlineData("eyJhbGciOiJIUzI1NiJ9.aGVsbG8.c2ln")]
        public void TextThatIsNotJsonWebToken(string query)
        {
            Assert.Null(Get<Jwt>(query));
        }

        [Theory]
        [InlineData("f47ac10b-58cc-4372-a567-0e02b2c3d479", "Version:|4 (random)|Variant:|RFC 9562|Lower case:|f47ac10b-58cc-4372-a567-0e02b2c3d479|Upper case:|F47AC10B-58CC-4372-A567-0E02B2C3D479|Digits only:|f47ac10b58cc4372a5670e02b2c3d479")]
        [InlineData("F47AC10B58CC4372A5670E02B2C3D479", "Version:|4 (random)|")]
        [InlineData("{f47ac10b-58cc-4372-a567-0e02b2c3d479}", "Version:|4 (random)|")]
        [InlineData("(f47ac10b-58cc-4372-a567-0e02b2c3d479)", "Version:|4 (random)|")]
        // the examples of RFC 9562 for the versions that have a time
        [InlineData("C232AB00-9414-11EC-B3C8-9F6BDECED846", "Version:|1 (time and node)|Time:|2022-02-22T19:22:22.000Z|")]
        [InlineData("1EC9414C-232A-6B00-B3C8-9F6BDECED846", "Version:|6 (time and node, sortable)|Time:|2022-02-22T19:22:22.000Z|")]
        [InlineData("017F22E2-79B0-7CC3-98C4-DC0C0C07398F", "Version:|7 (Unix time and random)|Time:|2022-02-22T19:22:22.000Z|")]
        [InlineData("00000000-0000-0000-0000-000000000000", "Version:|Nil GUID (all zeros)|Lower case:|")]
        public void GuidDetails(string query, string expected)
        {
            Assert.StartsWith(expected, Get<GuidInfo>(query));
        }

        [Theory]
        [InlineData("f47ac10b58cc-4372-a567-0e02b2c3d479")]
        [InlineData("{f47ac10b-58cc-4372-a567-0e02b2c3d479)")]
        [InlineData("{f47ac10b-58cc-4372-a567-0e02b2c3d479")]
        [InlineData("f47ac10b-58cc-4372-a567-0e02b2c3d47")]
        [InlineData("g47ac10b-58cc-4372-a567-0e02b2c3d479")]
        [InlineData("guid")]
        public void TextThatIsNotGuid(string query)
        {
            Assert.Null(Get<GuidInfo>(query));
        }

        [Theory]
        [InlineData("192.168.1.0/24", "Network:|192.168.1.0/24|Netmask:|255.255.255.0|Wildcard:|0.0.0.255|Broadcast:|192.168.1.255|First host:|192.168.1.1|Last host:|192.168.1.254|Hosts:|254|Addresses:|256")]
        [InlineData("10.1.2.3/8", "Address:|10.1.2.3|Network:|10.0.0.0/8|Netmask:|255.0.0.0|Wildcard:|0.255.255.255|Broadcast:|10.255.255.255|First host:|10.0.0.1|Last host:|10.255.255.254|Hosts:|16,777,214|Addresses:|16,777,216")]
        [InlineData("192.168.1.5 / 31", "Address:|192.168.1.5|Network:|192.168.1.4/31|Netmask:|255.255.255.254|Wildcard:|0.0.0.1|First address:|192.168.1.4|Last address:|192.168.1.5|Addresses:|2")]
        [InlineData("1.2.3.4/32", "Network:|1.2.3.4/32|Netmask:|255.255.255.255|Wildcard:|0.0.0.0|First address:|1.2.3.4|Last address:|1.2.3.4|Addresses:|1")]
        [InlineData("0.0.0.0/0", "Network:|0.0.0.0/0|Netmask:|0.0.0.0|Wildcard:|255.255.255.255|Broadcast:|255.255.255.255|First host:|0.0.0.1|Last host:|255.255.255.254|Hosts:|4,294,967,294|Addresses:|4,294,967,296")]
        [InlineData("2001:db8::/32", "Network:|2001:db8::/32|First address:|2001:db8::|Last address:|2001:db8:ffff:ffff:ffff:ffff:ffff:ffff|Addresses:|2^96 = 79,228,162,514,264,337,593,543,950,336")]
        [InlineData("2001:db8::1/127", "Network:|2001:db8::/127|First address:|2001:db8::|Last address:|2001:db8::1|Addresses:|2")]
        public void NetworkInCidrNotation(string query, string expected)
        {
            Assert.Equal(expected, Get<Cidr>(query));
        }

        [Theory]
        [InlineData("192.168.1.0/33")]
        [InlineData("256.1.1.1/24")]
        [InlineData("192.168.1.0")]
        [InlineData("1/24")]
        [InlineData("10/24")]
        [InlineData("2001:db8::/129")]
        [InlineData("abc/24")]
        public void TextThatIsNotNetwork(string query)
        {
            Assert.Null(Get<Cidr>(query));
        }

        [Theory]
        [InlineData("nato kirill", "Kilo India Romeo India Lima Lima")]
        [InlineData("NATO ab 12", "Alfa Bravo / One Two")]
        [InlineData("nato x-y", "X-ray - Yankee")]
        public void NatoSpelling(string query, string expected)
        {
            Assert.Equal(expected, Get<Nato>(query));
        }

        [Fact]
        public void NatoAlphabet()
        {
            Assert.StartsWith("A|Alfa|B|Bravo|", Get<Nato>("nato"));
            Assert.EndsWith("|9|Nine", Get<Nato>("NATO alphabet"));
            Assert.Null(Get<Nato>("natok"));
        }

        [Theory]
        [InlineData("BOSS", "Bold", "\U0001D401\U0001D40E\U0001D412\U0001D412")]
        [InlineData("BOSS", "Double-struck", "\U0001D539\U0001D546\U0001D54A\U0001D54A")]
        [InlineData("BOSS", "Circled", "ⒷⓄⓈⓈ")]
        [InlineData("BOSS", "Fullwidth", "ＢＯＳＳ")]
        [InlineData("a b", "Fullwidth", "ａ\u3000ｂ")]
        [InlineData("boss", "Small capitals", "ʙᴏꜱꜱ")]
        [InlineData("boss", "Upside down", "ssoq")]
        [InlineData("Hello", "Script", "ℋℯ\U0001D4C1\U0001D4C1ℴ")]
        [InlineData("h", "Italic", "ℎ")]
        [InlineData("CHIRZ", "Fraktur", "ℭℌℑℜℨ")]
        [InlineData("CHNPQRZ", "Double-struck", "ℂℍℕℙℚℝℤ")]
        [InlineData("123", "Bold", "\U0001D7CF\U0001D7D0\U0001D7D1")]
        [InlineData("10", "Circled", "①⓪")]
        [InlineData("19", "Negative circled", "❶❾")]
        [InlineData("az", "Monospace", "\U0001D68A\U0001D6A3")]
        [InlineData("AZ", "Sans-serif bold italic", "\U0001D63C\U0001D655")]
        [InlineData("ab", "Strikethrough", "a\u0336b\u0336")]
        // a character that a style does not have is not changed
        [InlineData("é!", "Bold", "é!")]
        [InlineData("1", "Italic", "1")]
        public void TextInUnicodeStyle(string text, string style, string expected)
        {
            var styles = TextStyles.GetStyles(text);
            Assert.Equal(expected, styles.Single(s => s.name == style).text);
        }

        [Fact]
        public void EveryStyledCharacterHasName()
        {
            // a wrong code point in the table of a style is an unassigned character
            foreach (var (name, text) in TextStyles.GetStyles("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789"))
            {
                foreach (var codePoint in text.EnumerateCodePoints())
                {
                    Assert.True(UnicodeDatabase.GetName(codePoint) != null, $"{name}: U+{codePoint:X4} has no name");
                }
            }
        }

        [Fact]
        public void FancyTextQuery()
        {
            var result = Get<TextStyles>("fancy BOSS");
            Assert.StartsWith("Bold:|\U0001D401\U0001D40E\U0001D412\U0001D412|Italic:|", result);
            // an ordinal comparison: "B" with a combining mark after it is another letter for a culture
            Assert.Contains("|Zalgo:|B", result, StringComparison.Ordinal);
            Assert.Null(Get<TextStyles>("fancy"));
            Assert.Null(Get<TextStyles>("fancy "));
            Assert.Null(Get<TextStyles>("fancyBOSS"));
        }

        [Fact]
        public void ZalgoTextIsTextWithCombiningMarks()
        {
            var zalgo = TextStyles.Zalgo("Quick Info");
            Assert.True(zalgo.Length >= "Quick Info".Length + 9 * 4);
            Assert.Equal("Quick Info", new string(zalgo.Where(c => c < '\u0300' || c > '\u036F').ToArray()));
            Assert.StartsWith("Q", Get<TextStyles>("zalgo Quick Info"), StringComparison.Ordinal);
        }

        [Theory]
        [InlineData("&quot;", "HTML decoded:|\"|U+0022")]
        [InlineData("&lt;", "HTML decoded:|<|U+003C")]
        [InlineData("&apos;", "HTML decoded:|'|U+0027")]
        [InlineData("&#39;", "HTML decoded:|'|U+0027")]
        [InlineData("&#x1F352;", "HTML decoded:|\U0001F352|U+1F352")]
        [InlineData("&euro;", "HTML decoded:|€|U+20AC")]
        [InlineData("a &lt; b &amp;&amp; c", "HTML decoded:|a < b && c")]
        [InlineData("&lt;b&gt;", "HTML decoded:|<b>")]
        public void HtmlEntity(string query, string expected)
        {
            Assert.Equal(expected, Get<HtmlEntities>(query));
        }

        [Theory]
        [InlineData("a & b")]
        [InlineData("&notanentity;")]
        [InlineData("AT&T;")]
        [InlineData("&;")]
        [InlineData("quot")]
        public void TextWithoutHtmlEntity(string query)
        {
            Assert.Null(Get<HtmlEntities>(query));
        }

        [Fact]
        public void HtmlEntityTable()
        {
            var table = Get<HtmlEntities>("html entities");
            Assert.StartsWith("&amp;|&|&#38;|ampersand|&lt;|<|&#60;|less than|", table);
            Assert.Contains("|&euro;|€|&#8364;|euro|", table);

            // An entity that is not decoded would be displayed with the code of its first character, "&".
            Assert.Single(table.Split('|'), cell => cell == "&#38;");

            Assert.Equal("lt", HtmlEntities.GetEntityName('<'));
            Assert.Equal("amp", HtmlEntities.GetEntityName('&'));
            Assert.Null(HtmlEntities.GetEntityName('a'));
            Assert.Contains("HTML:|&lt;", Get<Unicode>("<"));
            Assert.DoesNotContain("HTML:", Get<Unicode>("a"));
        }

        [Theory]
        [InlineData("password", 20)]
        [InlineData("Password", 20)]
        [InlineData("pwd", 20)]
        [InlineData("password 32", 32)]
        [InlineData("password 4", 4)]
        [InlineData("password 128", 128)]
        public void RandomPasswords(string query, int length)
        {
            var parts = Get<Password>(query).Split('|');
            Assert.Equal(6, parts.Length);
            var passwords = new[] { parts[1], parts[3], parts[5] };
            Assert.All(passwords, p => Assert.Equal(length, p.Length));

            Assert.Contains(passwords[0], c => char.IsLower(c));
            Assert.Contains(passwords[0], c => char.IsUpper(c));
            Assert.Contains(passwords[0], c => char.IsDigit(c));
            Assert.Contains(passwords[0], c => !char.IsLetterOrDigit(c));
            Assert.All(passwords[1], c => Assert.True(char.IsLetterOrDigit(c)));
            Assert.All(passwords[2], c => Assert.True(char.IsLower(c) || char.IsDigit(c)));
            Assert.All(string.Concat(passwords), c => Assert.InRange(c, '!', '~'));

            Assert.NotEqual(Get<Password>(query), Get<Password>(query));
        }

        [Theory]
        [InlineData("password 3")]
        [InlineData("password 129")]
        [InlineData("passwords")]
        [InlineData("password abc")]
        [InlineData("my password")]
        public void TextThatIsNotPasswordQuery(string query)
        {
            Assert.Null(Get<Password>(query));
        }

        [Theory]
        [InlineData("red", "Hex:|#FF0000|RGB:|rgb(255, 0, 0)|HSL:|hsl(0, 100%, 50%)|HSV:|hsv(0, 100%, 100%)|CMYK:|cmyk(0%, 100%, 100%, 0%)|OKLCH:|oklch(0.628 0.258 29.23)")]
        [InlineData("white", "HSL:|hsl(0, 0%, 100%)|HSV:|hsv(0, 0%, 100%)|CMYK:|cmyk(0%, 0%, 0%, 0%)|OKLCH:|oklch(1 0 0)")]
        [InlineData("black", "HSL:|hsl(0, 0%, 0%)|HSV:|hsv(0, 0%, 0%)|CMYK:|cmyk(0%, 0%, 0%, 100%)|OKLCH:|oklch(0 0 0)")]
        [InlineData("#336699", "HSL:|hsl(210, 50%, 40%)|HSV:|hsv(210, 66.7%, 60%)|CMYK:|cmyk(66.7%, 33.3%, 0%, 40%)")]
        [InlineData("blue", "HSL:|hsl(240, 100%, 50%)|HSV:|hsv(240, 100%, 100%)|CMYK:|cmyk(100%, 100%, 0%, 0%)|OKLCH:|oklch(0.452 0.313 264.05)")]
        public void ColorNotations(string query, string expected)
        {
            Assert.Contains(expected, Get<Color>(query));
        }

        [Theory]
        [InlineData("hsl(120, 100%, 50%)", "RGB(0,255,0)")]
        [InlineData("hsl(210, 50%, 40%)", "RGB(51,102,153)")]
        [InlineData("hsl 210 50 40", "RGB(51,102,153)")]
        [InlineData("HSL(210deg 50% 40% / 0.5)", "RGB(51,102,153)")]
        [InlineData("hsla(210, 50%, 40%, 0.5)", "RGB(51,102,153)")]
        [InlineData("hsl(-150, 50%, 40%)", "RGB(51,102,153)")]
        [InlineData("hsv(210, 66.7%, 60%)", "RGB(51,102,153)")]
        [InlineData("hsb(0, 100%, 100%)", "RGB(255,0,0)")]
        [InlineData("cmyk(0%, 100%, 100%, 0%)", "RGB(255,0,0)")]
        [InlineData("cmyk 66.7 33.3 0 40", "RGB(51,102,153)")]
        [InlineData("oklch(0.628 0.258 29.23)", "RGB(255,0,0)")]
        [InlineData("oklch(62.8% 0.258 29.23)", "RGB(255,0,0)")]
        [InlineData("oklch(1 0 0)", "RGB(255,255,255)")]
        [InlineData("oklch(0 0 0)", "RGB(0,0,0)")]
        public void ColorFromNotation(string query, string expected)
        {
            Assert.StartsWith(expected, Get<Color>(query));
        }

        [Theory]
        [InlineData("hsl")]
        [InlineData("hsl(1, 2)")]
        [InlineData("hsl(a, b, c)")]
        [InlineData("hsl 120 150 50")]
        [InlineData("hsl(120, 50%, 50%, 1, 1)")]
        [InlineData("cmyk(1, 2, 3)")]
        [InlineData("oklch(2 0.1 30)")]
        [InlineData("hslx(120, 50%, 50%)")]
        public void TextThatIsNotColorNotation(string query)
        {
            Assert.Null(Get<Color>(query));
        }

        [Fact]
        public void ColorConversionsAreReversible()
        {
            var colors = new[] { (0, 0, 0), (255, 255, 255), (255, 0, 0), (0, 255, 0), (0, 0, 255), (51, 102, 153), (23, 145, 175), (128, 128, 128), (1, 2, 3), (254, 253, 252), (255, 192, 203), (10, 200, 90) };
            foreach (var color in colors)
            {
                var (r, g, b) = color;
                var hsl = ColorSpaces.RgbToHsl(r, g, b);
                Assert.Equal(color, ColorSpaces.HslToRgb(hsl.h, hsl.s, hsl.l));
                var hsv = ColorSpaces.RgbToHsv(r, g, b);
                Assert.Equal(color, ColorSpaces.HsvToRgb(hsv.h, hsv.s, hsv.v));
                var cmyk = ColorSpaces.RgbToCmyk(r, g, b);
                Assert.Equal(color, ColorSpaces.CmykToRgb(cmyk.c, cmyk.m, cmyk.y, cmyk.k));
                var oklch = ColorSpaces.RgbToOklch(r, g, b);
                Assert.Equal(color, ColorSpaces.OklchToRgb(oklch.l, oklch.c, oklch.h));
            }
        }

        [Theory]
        [InlineData("#fff on #777", "Contrast ratio: 4.48:1|#FFFFFF on #777777|Text, level AA (4.5:1):|fail|Text, level AAA (7:1):|fail|Large text, level AA (3:1):|pass|Large text, level AAA (4.5:1):|fail|Graphics and controls, level AA (3:1):|pass")]
        [InlineData("black on white", "Contrast ratio: 21:1|#000000 on #FFFFFF|Text, level AA (4.5:1):|pass|Text, level AAA (7:1):|pass|")]
        [InlineData("White on Black", "Contrast ratio: 21:1|#FFFFFF on #000000|")]
        [InlineData("white on white", "Contrast ratio: 1:1|")]
        [InlineData("#767676 on #FFFFFF", "Contrast ratio: 4.54:1|#767676 on #FFFFFF|Text, level AA (4.5:1):|pass|")]
        [InlineData("rgb(255, 255, 255) on hsl(0, 0%, 0%)", "Contrast ratio: 21:1|")]
        [InlineData("contrast of navy and gold", "Contrast ratio: 1")]
        public void ContrastOfTwoColors(string query, string expected)
        {
            Assert.StartsWith(expected, Get<ColorContrast>(query));
        }

        [Fact]
        public void ColorSampleHasBothColors()
        {
            var result = (IEnumerable<object>)new ColorContrast().GetResult(new Query("#fff on #777"));
            var sample = result.OfType<Node>().Single(n => n.Style == NodeStyles.ColorSample);
            Assert.Equal("#FFFFFF", sample[NodeStyles.Foreground]);
            Assert.Equal("#777777", sample[NodeStyles.Background]);
        }

        [Theory]
        [InlineData("red on")]
        [InlineData("lights on main street")]
        [InlineData("#fff on notacolor")]
        [InlineData("#ffff on #777")]
        [InlineData("red")]
        public void TextThatIsNotTwoColors(string query)
        {
            Assert.Null(Get<ColorContrast>(query));
        }

        [Theory]
        [InlineData("13", "ASCII 13 = 0x0D = CR (Carriage Return) \\r")]
        [InlineData("0x0D", "ASCII 13 = 0x0D = CR (Carriage Return) \\r")]
        [InlineData("0D", "ASCII 13 = 0x0D = CR (Carriage Return) \\r")]
        [InlineData("CR", "ASCII 13 = 0x0D = CR (Carriage Return) \\r")]
        [InlineData("\\r", "ASCII 13 = 0x0D = CR (Carriage Return) \\r")]
        [InlineData("\\n", "ASCII 10 = 0x0A = LF (Line Feed) \\n")]
        [InlineData("0", "ASCII 0 = 0x00 = NUL (Null) \\0")]
        [InlineData("27", "ASCII 27 = 0x1B = ESC (Escape) \\e")]
        [InlineData("FF", "ASCII 12 = 0x0C = FF (Form Feed) \\f")]
        [InlineData("DC1", "ASCII 17 = 0x11 = DC1 (Device Control 1 (XON))")]
        [InlineData("32", "ASCII 32 = 0x20 = SP (Space)")]
        [InlineData("65", "ASCII 65 = 0x41 = A")]
        [InlineData("0x41", "ASCII 65 = 0x41 = A")]
        [InlineData("126", "ASCII 126 = 0x7E = ~")]
        [InlineData("127", "ASCII 127 = 0x7F = DEL (Delete)")]
        [InlineData("DEL", "ASCII 127 = 0x7F = DEL (Delete)")]
        public void AsciiCode(string query, string expected)
        {
            Assert.Equal(expected, Get<Ascii>(query));
        }

        [Theory]
        [InlineData("128")]
        [InlineData("-1")]
        [InlineData("cr")]
        [InlineData("a")]
        [InlineData("0b1010")]
        [InlineData("\\x")]
        [InlineData("1.5")]
        public void TextThatIsNotAsciiCode(string query)
        {
            Assert.Null(Get<Ascii>(query));
        }

        [Fact]
        public void AsciiTableHasNamesOfControlCodes()
        {
            var table = "|" + Get<Ascii>("ascii") + "|";
            Assert.Contains("|0|0|NUL|", table);
            Assert.Contains("|10|A|LF|", table);
            Assert.Contains("|13|D|CR|", table);
            Assert.Contains("|27|1B|ESC|", table);
            Assert.Contains("|32|20|SP|", table);
            Assert.Contains("|65|41|A|", table);
            Assert.Contains("|127|7F|DEL|", table);
            Assert.Contains("|160|A0|NBSP|", table);
            Assert.Contains("|233|E9|é|", table);
        }

        private static readonly Unicode unicode = new Unicode();

        /// <summary>
        /// The names of the characters of a result of the Unicode processor, in the order of the result.
        /// </summary>
        private static string[] GetNames(string query)
        {
            var nodes = new List<Node>();
            CollectNodes(unicode.GetResult(new Query(query)), nodes);
            return nodes.Where(n => n.Style == NodeStyles.MainAnswer).Select(n => n.Text).ToArray();
        }

        private static void CollectNodes(object item, List<Node> nodes)
        {
            if (item is Node node)
            {
                nodes.Add(node);
                if (node.List != null)
                {
                    foreach (var child in node.List)
                    {
                        CollectNodes(child, nodes);
                    }
                }
            }
            else if (item is IEnumerable<object> list)
            {
                foreach (var child in list)
                {
                    CollectNodes(child, nodes);
                }
            }
        }

        [Fact]
        public void CharactersAreFoundBeforeBlockThatHasQueryInsideItsName()
        {
            // "Tibetan" has "eta" inside
            var names = GetNames("eta");
            Assert.Contains("GREEK SMALL LETTER ETA", names);
            Assert.Contains("GREEK CAPITAL LETTER ETA", names);
            Assert.DoesNotContain(names, n => n.Contains("TIBETAN"));
        }

        [Theory]
        [InlineData("Tibetan", "TIBETAN SYLLABLE OM")]
        [InlineData("tibet", "TIBETAN SYLLABLE OM")]
        [InlineData("Arrows", "LEFTWARDS ARROW")]
        [InlineData("arrow", "LEFTWARDS ARROW")]
        // no character has a word that starts with "ibeta", so the block that has it in its name is listed
        [InlineData("ibeta", "TIBETAN SYLLABLE OM")]
        public void BlockIsFoundByNameOrStartOfName(string query, string expected)
        {
            Assert.Equal(expected, GetNames(query)[0]);
        }

        [Theory]
        [InlineData("heart")]
        [InlineData("cat")]
        [InlineData("unicode cat")]
        [InlineData("unicode heart")]
        public void NamesWithWholeWordAreBeforeNamesWithStartOfWord(string query)
        {
            // The names of characters are in upper case, and the names of emoji of several code points,
            // such as "black cat" and "couple with heart: woman, man", are in lower case.
            var word = query.Split(' ').Last();
            var names = GetNames(query);
            bool hasWholeWord(string name) => name.Split(' ', '-', ':', ',').Contains(word, StringComparer.OrdinalIgnoreCase);

            // "HEART" is a whole word of "HEAVY BLACK HEART", and "HEARTS" in "BLACK HEART SUIT" is not there
            Assert.True(hasWholeWord(names[0]), names[0]);
            int firstWithout = Array.FindIndex(names, n => !hasWholeWord(n));
            if (firstWithout != -1)
            {
                Assert.DoesNotContain(names.Skip(firstWithout), hasWholeWord);
            }
        }

        [Fact]
        public void EmojiOfSeveralCodePointsIsListed()
        {
            // the name of the emoji, and then a face palm, a skin tone, a zero width joiner, a male sign and a variation selector
            var names = GetNames("\U0001F926\U0001F3FE\u200D\u2642\uFE0F");
            Assert.Equal(new[] { "man facepalming: medium-dark skin tone", "FACE PALM", "EMOJI MODIFIER FITZPATRICK TYPE-5", "ZERO WIDTH JOINER", "MALE SIGN", "VARIATION SELECTOR-16" }, names);

            // the flag of the United States is two regional indicator symbols
            names = GetNames("\U0001F1FA\U0001F1F8");
            Assert.Equal(new[] { "flag: United States", "REGIONAL INDICATOR SYMBOL LETTER U", "REGIONAL INDICATOR SYMBOL LETTER S" }, names);

            // two symbols that are not an emoji have no name

            Assert.Equal(new[] { "RIGHTWARDS ARROW", "LEFTWARDS ARROW" }, GetNames(" \u2192\u2190 "));
        }

        [Theory]
        [InlineData("E_FAIL", "E_FAIL|0x80004005 = -2147467259|Unspecified error.")]
        [InlineData("e_fail", "E_FAIL|0x80004005 = -2147467259|Unspecified error.")]
        [InlineData(" E_FAIL ", "E_FAIL|0x80004005 = -2147467259|Unspecified error.")]
        [InlineData("COR_E_INVALIDOPERATION", "COR_E_INVALIDOPERATION|0x80131509 = -2146233079")]
        [InlineData("0x80131509", "COR_E_INVALIDOPERATION")]
        [InlineData("COR_E_ARGUMENT", "E_INVALIDARG / COR_E_ARGUMENT|0x80070057 = -2147024809|One or more arguments are invalid.")]
        [InlineData("E_INVALIDARG", "E_INVALIDARG / COR_E_ARGUMENT|0x80070057 = -2147024809|One or more arguments are invalid.")]
        [InlineData("0x80070057", "E_INVALIDARG / COR_E_ARGUMENT|One or more arguments are invalid.")]
        [InlineData("E_PDB_NOT_FOUND", "E_PDB_NOT_FOUND|0x806D0005 = -2140340219")]
        [InlineData("0x8007012b", "E_PARTIAL_COPY / HR_FOR_ERROR_PARTIAL_COPY")]
        public void HResultByNameOrCode(string query, string expected)
        {
            Assert.Equal(expected, Get<HResult>(query));
        }

        [Fact]
        public void ErrorCodeByName()
        {
            Assert.Equal("ERROR_ACCESS_DENIED|0x00000005 = 5|Access is denied.", Get<Win32Error>("ERROR_ACCESS_DENIED"));
            Assert.StartsWith("STATUS_PENDING|0x00000103 = 259|", Get<NTStatusError>("STATUS_PENDING"));
            Assert.Null(Get<HResult>("E_NOSUCHNAME"));
            Assert.Null(Get<HResult>("FAIL"));
            Assert.Null(Get<Win32Error>("E_FAIL"));
        }

        private static readonly DateTimeOffset Now = new DateTimeOffset(2026, 12, 18, 12, 30, 0, TimeSpan.Zero);

        private static string GetDate(string query)
        {
            return GetTexts(new DateAndTime().GetResult(new Query(query), Now));
        }

        [Fact]
        public void CurrentTimeIsInIsoFormat()
        {
            Assert.Equal("2026-12-18T12:30:00Z", GetDate("utc"));
            Assert.Equal("2026-12-18T12:30:00Z", GetDate(" UTC "));
            Assert.Equal(Now.ToUnixTimeSeconds().ToString(), GetDate("unix time"));
            Assert.Matches(@"^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}Z$", Get<DateAndTime>("utc"));
        }

        [Theory]
        [InlineData("1700000000", "UTC:|2023-11-14T22:13:20Z|Day:|Tuesday, November 14, 2023|UNIX time:|1700000000|Day of year:|318|ISO week:|2023-W46|From today (UTC):|1130 days ago")]
        [InlineData("1700000000000", "UTC:|2023-11-14T22:13:20Z|Day:|Tuesday, November 14, 2023|UNIX time (ms):|1700000000000|")]
        [InlineData("2026-12-25", "Date:|2026-12-25|Day:|Friday, December 25, 2026|UNIX time:|1798156800|Day of year:|359|ISO week:|2026-W52|From today (UTC):|in 7 days")]
        [InlineData("2026/12/25", "Date:|2026-12-25|")]
        [InlineData("December 25, 2026", "Date:|2026-12-25|")]
        [InlineData("25 Dec 2026", "Date:|2026-12-25|")]
        [InlineData("dec 25 2026", "Date:|2026-12-25|")]
        [InlineData("2026-12-18", "Date:|2026-12-18|Day:|Friday, December 18, 2026|UNIX time:|1797552000|Day of year:|352|ISO week:|2026-W51|From today (UTC):|today")]
        [InlineData("2026-12-17", "Date:|2026-12-17|Day:|Thursday, December 17, 2026|UNIX time:|1797465600|Day of year:|351|ISO week:|2026-W51|From today (UTC):|1 day ago")]
        // the first days of a year can be in the last week of the year before
        [InlineData("2021-01-03", "Date:|2021-01-03|Day:|Sunday, January 3, 2021|UNIX time:|1609632000|Day of year:|3|ISO week:|2020-W53|")]
        [InlineData("2024-12-30", "Date:|2024-12-30|Day:|Monday, December 30, 2024|UNIX time:|1735516800|Day of year:|365|ISO week:|2025-W01|")]
        [InlineData("2024-03-01 10:00", "UTC:|2024-03-01T10:00:00Z|Day:|Friday, March 1, 2024|UNIX time:|1709287200|")]
        [InlineData("2024-03-01T10:00:00Z", "UTC:|2024-03-01T10:00:00Z|")]
        [InlineData("2024-03-01 10:00 +02:00", "UTC:|2024-03-01T08:00:00Z|")]
        [InlineData("2024-03-01T10:00:00-0800", "UTC:|2024-03-01T18:00:00Z|")]
        [InlineData("2024-03-01T01:00:00.123+02:00", "UTC:|2024-02-29T23:00:00Z|Day:|Thursday, February 29, 2024|")]
        [InlineData("today", "UTC:|2026-12-18T12:30:00Z|")]
        public void DateOrTime(string query, string expected)
        {
            Assert.StartsWith(expected, GetDate(query));
        }

        [Theory]
        [InlineData("days until 2027-01-01", "14 days|From:|Friday, 2026-12-18|To:|Friday, 2027-01-01|Weeks:|2 weeks")]
        [InlineData("How many days until January 1, 2027?", "14 days|From:|Friday, 2026-12-18|To:|Friday, 2027-01-01|Weeks:|2 weeks")]
        [InlineData("until 2026-12-19", "1 day|From:|Friday, 2026-12-18|To:|Saturday, 2026-12-19")]
        [InlineData("days since 2026-12-01", "17 days|From:|Tuesday, 2026-12-01|To:|Friday, 2026-12-18|Weeks:|2 weeks 3 days")]
        [InlineData("since 2025-11-17", "396 days|From:|Monday, 2025-11-17|To:|Friday, 2026-12-18|Weeks:|56 weeks 4 days|Calendar:|1 year 1 month 1 day")]
        [InlineData("2024-03-01 to 2024-12-25", "299 days|From:|Friday, 2024-03-01|To:|Wednesday, 2024-12-25|Weeks:|42 weeks 5 days|Calendar:|9 months 24 days")]
        [InlineData("2024-12-25 - 2024-03-01", "299 days|From:|Friday, 2024-03-01|To:|Wednesday, 2024-12-25|")]
        [InlineData("days between 2024-01-01 and 2025-01-01", "366 days|From:|Monday, 2024-01-01|To:|Wednesday, 2025-01-01|Weeks:|52 weeks 2 days|Calendar:|1 year")]
        [InlineData("today to tomorrow", "1 day|")]
        public void DaysBetweenDates(string query, string expected)
        {
            Assert.StartsWith(expected, GetDate(query));
        }

        [Theory]
        [InlineData("2026-12-18 + 90 days", "2027-03-18")]
        [InlineData("2026-12-18 +90 days", "2027-03-18")]
        [InlineData("2026-12-18 - 1 day", "2026-12-17")]
        [InlineData("today + 2 weeks", "2027-01-01")]
        [InlineData("today plus 1 month", "2027-01-18")]
        [InlineData("tomorrow + 1 year", "2027-12-19")]
        [InlineData("2 weeks from today", "2027-01-01")]
        [InlineData("90 days after 2026-12-18", "2027-03-18")]
        [InlineData("3 months before 2026-12-18", "2026-09-18")]
        [InlineData("2024-02-29 + 1 year", "2025-02-28")]
        [InlineData("2024-01-31 + 1 month", "2024-02-29")]
        public void DateAfterNumberOfDays(string query, string expected)
        {
            Assert.StartsWith("Date:|" + expected + "|Day:|", GetDate(query));
        }

        [Theory]
        [InlineData("2026-13-01")]
        [InlineData("2026-02-30")]
        [InlineData("to 2027-01-01")]
        [InlineData("today + 90")]
        [InlineData("5 days")]
        [InlineData("12345678")]
        [InlineData("4255551234")]
        [InlineData("99999999")]
        [InlineData("today + 999999 years")]
        [InlineData("today - 999999 days")]
        [InlineData("2024-03-01 25:00")]
        [InlineData("1/2")]
        [InlineData("12/25/2026")]
        [InlineData("days until someday")]
        public void TextThatIsNotDate(string query)
        {
            Assert.Null(GetDate(query));
        }

        [Fact]
        public void TableIsRenderedAsTextWithTabs()
        {
            var table = NodeFactory.NameValueTable(null, null, ("A:", "1"), ("B:", "2"));
            Assert.Equal("A:\t1" + Environment.NewLine + "B:\t2", TextRenderer.Render(table));
        }

        [Fact]
        public void ResultIsRenderedAsText()
        {
            var result = new object[]
            {
                NodeFactory.SectionHeader("Header"),
                "text\nsecond line",
                NodeFactory.FixedParagraph("paragraph"),
                new Node { Style = NodeStyles.ColorSwatchLarge, Text = "#FF0000" },
                NodeFactory.Hyperlink("https://example.com"),
                NodeFactory.Hyperlink("https://example.com", "example"),
                new Node { Style = NodeStyles.Card, Text = "card", List = new object[] { NodeFactory.Answer("in the card") } },
                NodeFactory.Answer("last")
            };

            var expected = string.Join(Environment.NewLine,
                "Header",
                "text",
                "second line",
                "paragraph",
                "https://example.com",
                "example (https://example.com)",
                "",
                "card",
                "in the card",
                "",
                "last");
            Assert.Equal(expected, TextRenderer.Render(result));
        }

        [Fact]
        public void ResultsOfSeveralProcessorsAreSeparatedByEmptyLine()
        {
            var results = new (string, object)[] { ("First", "1"), ("Empty", new object[0]), ("Second", NodeFactory.Answer("2")) };
            Assert.Equal("1" + Environment.NewLine + Environment.NewLine + "2", TextRenderer.Render(results));
            Assert.Equal("", TextRenderer.Render(new (string, object)[0]));
        }

        [Fact]
        public void HelpHasEntryOfEveryProcessor()
        {
            var engine = new Engine();
            var results = engine.GetResults(new Query("?")).ToArray();
            var text = TextRenderer.Render(results);
            Assert.Contains("15% of 80", text);
            Assert.Contains("nato quick", text);
            Assert.Contains("password", text);
        }

        [Theory]
        [InlineData("hello")]
        [InlineData("255")]
        [InlineData("fancy BOSS")]
        [InlineData("#fff on #777")]
        [InlineData("2026-12-25")]
        [InlineData("192.168.1.0/24")]
        [InlineData("SGVsbG8=")]
        [InlineData("&quot;")]
        [InlineData("0b1010")]
        [InlineData("2^64")]
        [InlineData("1/3")]
        [InlineData("E_FAIL")]
        [InlineData("\U0001F926\U0001F3FE\u200D\u2642\uFE0F")]
        [InlineData("ascii")]
        [InlineData("html entities")]
        [InlineData("-")]
        [InlineData("%")]
        [InlineData("&")]
        [InlineData("/")]
        [InlineData("1/")]
        [InlineData("0b")]
        [InlineData("0x")]
        [InlineData("+ 1 day")]
        [InlineData("on")]
        [InlineData(" on ")]
        [InlineData("=")]
        [InlineData("==")]
        [InlineData("....")]
        [InlineData("\uD83E")]
        public void EveryProcessorAnswersWithoutException(string query)
        {
            var engine = new Engine();
            var results = engine.GetResults(new Query(query)).ToArray();
            TextRenderer.Render(results);
        }
    }
}
