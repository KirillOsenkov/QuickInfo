using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Xunit;

namespace QuickInfo.Tests
{
    public partial class AnswerTests
    {
        private static string[] GetProcessors(string query)
        {
            return new Engine().GetResults(new Query(query)).Select(r => r.processorName).ToArray();
        }

        [Fact]
        public void AnswerOfQueryIsBeforeMatchesOfSearch()
        {
            // "red" is a color, and it is the start of the name of the airport of Redding
            var processors = GetProcessors("red");
            Assert.Equal("Color", processors[0]);
            Assert.Contains("AirportCodes", processors);

            // a number: its hex form and its factors before the error codes with this number
            processors = GetProcessors("5");
            Assert.True(Array.IndexOf(processors, "Hex") < Array.IndexOf(processors, "Factor"));
            Assert.True(Array.IndexOf(processors, "Factor") < Array.IndexOf(processors, "Win32Error"));
            Assert.True(Array.IndexOf(processors, "Roman") < Array.IndexOf(processors, "Win32Error"));
        }

        [Theory]
        [InlineData("SZX", "Shenzhen Bao'an International Airport")]
        [InlineData("IST", "Istanbul Airport")]
        [InlineData("isl", "Istanbul Atatürk Airport")]
        [InlineData("BSZ", "Manas International Airport")]
        [InlineData("JRO", "Kilimanjaro International Airport")]
        [InlineData("LAS", "Harry Reid International Airport")]
        [InlineData("PUJ", "Punta Cana International Airport")]
        [InlineData("TFU", "Chengdu Tianfu International Airport")]
        [InlineData("punta cana", "Punta Cana International Airport")]
        [InlineData("izmir", "Adnan Menderes International Airport")]
        [InlineData("santorini", "Santorini International Airport")]
        [InlineData("juneau", "Juneau International Airport")]
        [InlineData("HRK", "Kharkiv International Airport|Kharkiv, Ukraine")]
        // the place of the first powered flight on another planet, from airportcod.es
        [InlineData("IGY", "Wright Brothers Field|Jezero Crater, Mars")]
        [InlineData("kharkiv", "Kharkiv International Airport")]
        public void AirportsAddedLater(string query, string expected)
        {
            Assert.StartsWith(expected, Get<AirportCodes>(query));
        }

        [Theory]
        [InlineData("SEA", true)]
        [InlineData("SZX", true)]
        // airportcod.es has no page for these airports
        [InlineData("PUJ", false)]
        [InlineData("GCN", false)]
        public void AirportPageIsLinkedIfSiteHasIt(string query, bool expected)
        {
            Assert.Equal(expected, Get<AirportCodes>(query).Contains("https://airportcod.es/#airport/" + query.ToLowerInvariant()));
        }

        [Theory]
        // Bishkek, Astana, Chișinău, Siem Reap and Palm Beach have new codes,
        // and KIA was never the code of Kilimanjaro
        [InlineData("FRU", "Manas")]
        [InlineData("TSE", "Astana")]
        [InlineData("KIA", "Kilimanjaro")]
        [InlineData("KIV", "Chișinău")]
        [InlineData("REP", "Siem Reap")]
        [InlineData("PBI", "Palm Beach")]
        public void ReplacedAirportCodes(string query, string airport)
        {
            // "TSE" is still the start of a word in the name of another airport
            Assert.DoesNotContain(airport, Get<AirportCodes>(query) ?? "");
        }

        [Theory]
        [InlineData("RMO", "Chișinău International Airport")]
        [InlineData("SAI", "Siem Reap-Angkor International Airport")]
        [InlineData("DJT", "President Donald J. Trump International Airport")]
        [InlineData("SNA", "Orange County Airport")]
        public void AirportCodesOfToday(string query, string expected)
        {
            Assert.StartsWith(expected, Get<AirportCodes>(query));
        }

        [Theory]
        // closed, and kept in the list: airportcod.es has pages for Tegel and Schönefeld and none for Tempelhof
        [InlineData("TXL", "Berlin Tegel Airport", true)]
        [InlineData("SXF", "Berlin Schönefeld Airport", true)]
        [InlineData("THF", "Berlin Tempelhof Airport", false)]
        public void OldAirportsOfBerlin(string query, string expected, bool hasPage)
        {
            var result = Get<AirportCodes>(query);
            Assert.StartsWith(expected + "|Berlin, Germany", result);
            Assert.Equal(hasPage, result.Contains("https://airportcod.es/#airport/" + query.ToLowerInvariant()));
            Assert.Contains(expected, Get<AirportCodes>("berlin"));
        }

        [Fact]
        public void AirportCodeThatIsAlsoNameOfPlace()
        {
            // the airport with this code is first, then the airports of the place with this name
            var goa = Get<AirportCodes>("goa");
            Assert.StartsWith("Cristoforo Colombo Airport|Genoa, Italy", goa);
            Assert.Contains("Goa International Airport", goa);
            Assert.Contains("Manohar International Airport", goa);

            var kos = Get<AirportCodes>("KOS");
            Assert.StartsWith("Sihanouk International Airport", kos);
            Assert.Contains("Kos International Airport", kos);

            var usa = Get<AirportCodes>("usa");
            Assert.StartsWith("Concord-Padgett Regional Airport", usa);
            Assert.Contains("Lehigh Valley International Airport", usa);

            // one airport: no place has the name "SEA", and Van is the city of the airport VAN itself
            Assert.Equal(1, Get<AirportCodes>("SEA").Split(new[] { "Airport code: " }, StringSplitOptions.None).Length - 1);
            Assert.Equal(1, Get<AirportCodes>("van").Split(new[] { "Airport code: " }, StringSplitOptions.None).Length - 1);
        }

        [Fact]
        public void EveryProcessorHasNameToDisplay()
        {
            var engine = new Engine();
            foreach (var processor in engine.Processors)
            {
                var type = processor.GetType();
                var attribute = type.GetCustomAttribute<ProcessorAttribute>();
                Assert.True(attribute != null, type.Name + " has no ProcessorAttribute");
                Assert.False(string.IsNullOrWhiteSpace(attribute.Name));
                Assert.Equal(attribute.Name, Engine.GetDisplayName(type.Name));
            }

            Assert.Equal("NTSTATUS", Engine.GetDisplayName("NTStatusError"));
            Assert.Equal("Color contrast", Engine.GetDisplayName("ColorContrast"));
            Assert.Equal("NoSuchProcessor", Engine.GetDisplayName("NoSuchProcessor"));
        }

        [Theory]
        [InlineData("CNY")]
        [InlineData("yuan")]
        [InlineData("renminbi")]
        [InlineData("RMB")]
        [InlineData("rmb")]
        public void YuanIsFoundByItsNames(string name)
        {
            var rates = new ExchangeRates(new Dictionary<string, ExchangeRate>
            {
                ["cny"] = new ExchangeRate { code = "CNY", name = "Chinese Yuan", rate = 7f, inverseRate = 0.142857f },
            });

            Assert.True(Currency.TryParse("700 " + name + " in USD", out _, out _, out _));
            Assert.Equal("700 CNY = 100.00 USD", GetTexts(Currency.GetResult(rates, 700, name, "usd")));
            Assert.Equal("100 USD = 700.00 CNY", GetTexts(Currency.GetResult(rates, 100, "dollars", name)));
        }

        [Fact]
        public void CurrencyResultHasDayOfRate()
        {
            var rates = new ExchangeRates(new Dictionary<string, ExchangeRate>
            {
                ["eur"] = new ExchangeRate { code = "EUR", name = "Euro", rate = 0.9f, inverseRate = 1.1f, date = new DateTime(2026, 12, 18, 0, 0, 1) },
                ["aed"] = new ExchangeRate { code = "AED", name = "U.A.E Dirham", rate = 3.67f, inverseRate = 0.2725f, date = new DateTime(2026, 12, 17, 12, 0, 0) },
            });

            Assert.Equal("952 AED = 259.42 USD|Exchange rate of 2026-12-17", GetTexts(Currency.GetResult(rates, 952, "AED", "USD")));
            Assert.Equal("10 USD = 9.00 EUR|Exchange rate of 2026-12-18", GetTexts(Currency.GetResult(rates, 10, "dollars", "euros")));

            // the older of the two rates
            Assert.EndsWith("|Exchange rate of 2026-12-17", GetTexts(Currency.GetResult(rates, 10, "EUR", "AED")));
        }

        [Theory]
        [InlineData("0", "STATUS_SUCCESS / STATUS_WAIT_0|The operation completed successfully.")]
        [InlineData("128", "STATUS_ABANDONED / STATUS_ABANDONED_WAIT_0|")]
        [InlineData("STATUS_SUCCESS", "STATUS_SUCCESS / STATUS_WAIT_0|0x00000000 = 0|")]
        [InlineData("STATUS_WAIT_0", "STATUS_SUCCESS / STATUS_WAIT_0|0x00000000 = 0|")]
        [InlineData("STATUS_FWP_TOO_MANY_CALLOUTS", "STATUS_FWP_TOO_MANY_BOOTTIME_FILTERS / STATUS_FWP_TOO_MANY_CALLOUTS|0xC0220018 = ")]
        public void NtStatusCodeWithTwoNames(string query, string expected)
        {
            Assert.StartsWith(expected, Get<NTStatusError>(query));
        }

        [Theory]
        [InlineData("1 2 3 4", "Median:|2.5|Standard deviation:|1.11803398874989|Sample standard deviation:|1.29099444873581|")]
        [InlineData("2 4 4 4 5 5 7 9", "Median:|4.5|Standard deviation:|2|Sample standard deviation:|2.1380899352994|")]
        [InlineData("9,1,100", "Median:|9|")]
        public void MedianAndStandardDeviation(string query, string expected)
        {
            Assert.Contains(expected, Get<NumberList>(query));
        }

        [Fact]
        public void CharacterIsFoundByPartOfWordWithHyphens()
        {
            var names = GetNames("pointing");
            Assert.NotEmpty(names);
            Assert.All(names, name => Assert.Contains("POINTING", name));
            Assert.Contains(names, name => name.Contains("-POINTING"));

            // U+FACE is named CJK COMPATIBILITY IDEOGRAPH-FACE: the code point is not a word
            Assert.DoesNotContain(GetNames("face"), name => name.Contains("IDEOGRAPH"));
        }

        private static readonly DateTimeOffset FormatNow = new DateTimeOffset(2026, 12, 18, 12, 30, 45, TimeSpan.Zero);

        private static string GetFormat(string query)
        {
            return GetTexts(new DotNetFormat().GetResult(new Query(query), FormatNow));
        }

        [Theory]
        [InlineData("format 1234.5 N2", "1,234.50")]
        [InlineData("Format 1234.5 n2", "1,234.50")]
        [InlineData("format 255 X4", "00FF")]
        [InlineData("format 255 x", "ff")]
        [InlineData("format 255 D6", "000255")]
        [InlineData("format 123456789012345678901234567890 X", "18EE90FF6C373E0EE4E3F0AD2")]
        [InlineData("format 0.256 P1", "25.6 %")]
        [InlineData("format 1234.5678 F2", "1234.57")]
        [InlineData("format 1234.5678 E2", "1.23E+003")]
        [InlineData("format 1234.5678 #,##0.0", "1,234.6")]
        [InlineData("format 5 000", "005")]
        [InlineData("format -5 +0;-0;zero", "-5")]
        [InlineData("1234.5:N2", "1,234.50")]
        [InlineData("255:X", "FF")]
        [InlineData("0.5:0.0%", "50.0%")]
        [InlineData("format now yyyy-MM-dd", "2026-12-18")]
        [InlineData("now:yyyy-MM-dd HH:mm", "2026-12-18 12:30")]
        [InlineData("NOW:HH:mm:ss", "12:30:45")]
        [InlineData("utcnow:O", "2026-12-18T12:30:45.0000000+00:00")]
        [InlineData("today:dddd", "Friday")]
        [InlineData("today:HH:mm", "00:00")]
        [InlineData("format now s", "2026-12-18T12:30:45")]
        [InlineData("format 2024-03-01 dddd, MMMM d", "Friday, March 1")]
        [InlineData("format 2024-03-01 10:00 t", "10:00")]
        [InlineData("format 2024-03-01 10:00 yyyy/MM/dd h:mm tt", "2024/03/01 10:00 AM")]
        public void DotNetFormatString(string query, string expected)
        {
            Assert.Equal(expected, GetFormat(query));
        }

        [Theory]
        [InlineData("12:30")]
        [InlineData("10:00")]
        [InlineData("16:9")]
        [InlineData("2001:db8::/32")]
        [InlineData("format 5 hello")]
        [InlineData("format now Q")]
        [InlineData("format abc N2")]
        [InlineData("format 1.5 X")]
        [InlineData("format 5")]
        [InlineData("now:")]
        [InlineData("tomorrow:dddd")]
        public void TextThatIsNotFormatQuery(string query)
        {
            Assert.Null(GetFormat(query));
        }

        [Fact]
        public void TableOfDotNetFormatStrings()
        {
            var table = GetFormat("format");
            Assert.StartsWith("Numbers: 1234.5678|C|¤1,234.57|currency|", table);
            Assert.Contains("|N2|1,234.57|decimals and separators of thousands|", table);
            Assert.Contains("|X4|00FF|integer 255 in hex|", table);
            Assert.Contains("|yyyy|2026|year|", table);
            Assert.Contains("|dddd|Friday|name of the day|", table);
            Assert.Contains("|s|2026-12-18T12:30:45|ISO 8601, sortable|", table);
            Assert.NotNull(Get<DotNetFormat>("format strings"));
        }

        // Friday in winter: Seattle is UTC-8, Berlin UTC+1, Tokyo UTC+9
        private static readonly DateTimeOffset ZoneNow = new DateTimeOffset(2026, 12, 18, 12, 30, 0, TimeSpan.Zero);

        private static string GetZone(string query)
        {
            return GetTexts(new TimeZones().GetResult(new Query(query), ZoneNow));
        }

        [Theory]
        [InlineData("3pm PST in CET", "15:00 PST = 00:00 CET, the next day|PST:|Fri 2026-12-18 15:00 (3:00 PM), UTC-08:00|CET:|Sat 2026-12-19 00:00 (12:00 AM), UTC+01:00|UTC:|2026-12-18T23:00:00Z")]
        [InlineData("3 PM pst to cet", "15:00 PST = 00:00 CET, the next day|")]
        [InlineData("15 PST in CET", "15:00 PST = 00:00 CET, the next day|")]
        [InlineData("15:30 Berlin to Tokyo", "15:30 Berlin = 23:30 Tokyo|Berlin:|Fri 2026-12-18 15:30 (3:30 PM), UTC+01:00|Tokyo:|Fri 2026-12-18 23:30 (11:30 PM), UTC+09:00|")]
        [InlineData("1am Tokyo in PST", "01:00 Tokyo = 08:00 PST, the day before|")]
        [InlineData("10:00 in Tokyo", "10:00 UTC = 19:00 Tokyo|UTC:|Fri 2026-12-18 10:00 (10:00 AM), UTC|")]
        [InlineData("5pm in london", "17:00 UTC = 17:00 London|")]
        [InlineData("noon EST in IST", "12:00 EST = 22:30 IST|")]
        [InlineData("midnight UTC in new york", "00:00 UTC = 19:00 New York, the day before|")]
        [InlineData("9am New York in London", "09:00 New York = 14:00 London|")]
        [InlineData("8:00 UTC+2 in UTC-5", "08:00 UTC+2 = 01:00 UTC-5|")]
        [InlineData("12:00 UTC in UTC+5:30", "12:00 UTC = 17:30 UTC+5:30|")]
        [InlineData("12:00 Europe/Berlin in America/Los_Angeles", "12:00 Europe/Berlin = 03:00 America/Los_Angeles|")]
        [InlineData("now UTC in Tokyo", "12:30 UTC = 21:30 Tokyo|")]
        // a date in summer: Seattle is UTC-7
        [InlineData("2026-07-01 12:00 UTC in Seattle", "12:00 UTC = 05:00 Seattle|UTC:|Wed 2026-07-01 12:00 (12:00 PM), UTC|Seattle:|Wed 2026-07-01 05:00 (5:00 AM), UTC-07:00|")]
        // the hour that is left out when the summer time starts
        [InlineData("2026-03-08 02:30 PST in UTC", "03:30 PST = 10:30 UTC|")]
        public void TimeInAnotherZone(string query, string expected)
        {
            Assert.StartsWith(expected, GetZone(query));
        }

        [Theory]
        [InlineData("time in Tokyo", "Fri 2026-12-18 21:30 (9:30 PM), UTC+09:00 Tokyo")]
        [InlineData("Tokyo time", "Fri 2026-12-18 21:30 (9:30 PM), UTC+09:00 Tokyo")]
        [InlineData("what time is it in tokyo?", "Fri 2026-12-18 21:30 (9:30 PM), UTC+09:00 Tokyo")]
        [InlineData("current time in PST", "Fri 2026-12-18 04:30 (4:30 AM), UTC-08:00 PST")]
        [InlineData("pacific time", "Fri 2026-12-18 04:30 (4:30 AM), UTC-08:00 Pacific")]
        [InlineData("time in Europe/Berlin", "Fri 2026-12-18 13:30 (1:30 PM), UTC+01:00 Europe/Berlin")]
        [InlineData("now in utc", "Fri 2026-12-18 12:30 (12:30 PM), UTC UTC")]
        [InlineData("time in India", "Fri 2026-12-18 18:00 (6:00 PM), UTC+05:30 India")]
        public void CurrentTimeInZone(string query, string expected)
        {
            Assert.Equal(expected, GetZone(query));
        }

        [Theory]
        [InlineData("5 km in miles")]
        [InlineData("100 ml in oz")]
        [InlineData("15 in tokyo")]
        [InlineData("3pm PST in Narnia")]
        [InlineData("3pm Narnia in PST")]
        [InlineData("time in Narnia")]
        [InlineData("25:00 PST in CET")]
        [InlineData("13pm PST in CET")]
        [InlineData("10:60 PST in CET")]
        [InlineData("unix time")]
        [InlineData("time")]
        [InlineData("10 USD in EUR")]
        [InlineData("2026-02-30 10:00 UTC in Tokyo")]
        public void TextThatIsNotTimeZoneQuery(string query)
        {
            Assert.Null(GetZone(query));
        }

        [Fact]
        public void DiceAreRolled()
        {
            for (int i = 0; i < 50; i++)
            {
                Assert.InRange(int.Parse(Get<RandomThings>("d20")), 1, 20);
                Assert.InRange(int.Parse(Get<RandomThings>("roll D6")), 1, 6);

                // 2d6+3: the total, and the two dice and the 3 that it is the sum of
                var parts = Get<RandomThings>("2d6+3").Split('|');
                var match = System.Text.RegularExpressions.Regex.Match(parts[1], @"^(\d) \+ (\d) \+ 3 = (\d+)$");
                Assert.True(match.Success, parts[1]);
                int first = int.Parse(match.Groups[1].Value);
                int second = int.Parse(match.Groups[2].Value);
                Assert.InRange(first, 1, 6);
                Assert.InRange(second, 1, 6);
                Assert.Equal((first + second + 3).ToString(), match.Groups[3].Value);
                Assert.Equal(parts[0], match.Groups[3].Value);

                Assert.Matches(@"^-?\d+\|\d+ - 5 = -?\d+$", Get<RandomThings>("1d4 - 5"));
            }
        }

        [Fact]
        public void RandomChoices()
        {
            var coins = new HashSet<string>();
            var numbers = new HashSet<string>();
            var picks = new HashSet<string>();
            for (int i = 0; i < 200; i++)
            {
                coins.Add(Get<RandomThings>("coin"));
                numbers.Add(Get<RandomThings>("random 1 3").Split('|')[0]);
                picks.Add(Get<RandomThings>("pick pizza, sushi, fish tacos"));
            }

            Assert.Equal(new[] { "Heads", "Tails" }, coins.OrderBy(c => c));
            Assert.Equal(new[] { "1", "2", "3" }, numbers.OrderBy(n => n));
            Assert.Equal(new[] { "fish tacos", "pizza", "sushi" }, picks.OrderBy(p => p));

            Assert.Equal("7|A random integer from 7 to 7", Get<RandomThings>("random 7 7"));
            Assert.EndsWith("|A random integer from 1 to 100", Get<RandomThings>("random 100"));
            Assert.EndsWith("|A random integer from 10 to 20", Get<RandomThings>("random number between 10 and 20"));
            Assert.EndsWith("|A random integer from 10 to 20", Get<RandomThings>("random 20-10"));
            Assert.EndsWith("|A random integer from -5 to 5", Get<RandomThings>("rand -5 5"));
            Assert.Contains(Get<RandomThings>("choose a b c"), new[] { "a", "b", "c" });

            var shuffled = Get<RandomThings>("shuffle a b c d e");
            Assert.Equal("a b c d e", string.Join(" ", shuffled.Split(' ').OrderBy(s => s)));
            Assert.Equal(new[] { "1", "2", "3" }, Get<RandomThings>("shuffle 3, 1, 2").Split(new[] { ", " }, StringSplitOptions.None).OrderBy(s => s));
        }

        [Fact]
        public void FillerText()
        {
            Assert.Equal("Lorem ipsum dolor sit amet.", Get<RandomThings>("lorem 5"));
            Assert.Equal("Lorem.", Get<RandomThings>("lorem 1"));

            var text = Get<RandomThings>("lorem");
            Assert.StartsWith("Lorem ipsum dolor sit amet, consectetur adipiscing elit, ", text);
            Assert.EndsWith(" anim id est laborum.", text);
            Assert.Equal(text, Get<RandomThings>("Lorem ipsum"));

            var longText = Get<RandomThings>("lorem 200");
            Assert.StartsWith(text, longText);
            Assert.Equal(200, longText.Split(' ').Length);
            Assert.EndsWith(".", longText);
        }

        [Theory]
        [InlineData("d1")]
        [InlineData("0d6")]
        [InlineData("101d6")]
        [InlineData("d1001")]
        [InlineData("random")]
        [InlineData("pick a")]
        [InlineData("lorem 0")]
        [InlineData("lorem 1001")]
        [InlineData("dice")]
        [InlineData("coins")]
        public void TextThatIsNotRandomQuery(string query)
        {
            Assert.Null(Get<RandomThings>(query));
        }

        [Theory]
        [InlineData("Ukraine", "Ukraine,Europe", "\U0001F1FA\U0001F1E6", "U+1F1FA U+1F1E6")]
        [InlineData("ukraine", "Ukraine,Europe", "\U0001F1FA\U0001F1E6", "U+1F1FA U+1F1E6")]
        // the calling code
        [InlineData("380", "Ukraine,Europe", "\U0001F1FA\U0001F1E6", "U+1F1FA U+1F1E6")]
        [InlineData("US", "US,Americas", "\U0001F1FA\U0001F1F8", "U+1F1FA U+1F1F8")]
        [InlineData("UK", "UK,Europe", "\U0001F1EC\U0001F1E7", "U+1F1EC U+1F1E7")]
        [InlineData("New Zealand", "New Zealand,Oceania", "\U0001F1F3\U0001F1FF", "U+1F1F3 U+1F1FF")]
        [InlineData("Curaçao", "Curaçao,Americas", "\U0001F1E8\U0001F1FC", "U+1F1E8 U+1F1FC")]
        public void CountryHasFlag(string query, string header, string flag, string codePoints)
        {
            var texts = Get<CountryCodes>(query);
            Assert.StartsWith(header + "|" + flag + "|officialName:|", texts);
            Assert.EndsWith("|Flag:|" + codePoints, texts);

            // a click on the code points displays the flag as an emoji
            var nodes = new List<Node>();
            CollectNodes(new CountryCodes().GetResult(new Query(query)), nodes);
            Assert.Contains(nodes, n => n.Style == NodeStyles.CharSample && n.Text == flag);
            Assert.Contains(nodes, n => n.Text == codePoints && n.SearchLink == flag);
        }

        [Theory]
        [InlineData("Narnia")]
        [InlineData("color")]
        [InlineData("")]
        public void TextThatIsNotCountry(string query)
        {
            Assert.Null(Get<CountryCodes>(query));
        }

        [Fact]
        public void SeveralGuids()
        {
            var guids = Get<RandomGuid>("guid 5").Split('|');
            Assert.Equal(5, guids.Length);
            Assert.Equal(5, guids.Distinct().Count());
            Assert.All(guids, g => Assert.True(Guid.TryParseExact(g, "D", out _)));

            Assert.Equal(3, Get<RandomGuid>("3 guids").Split('|').Length);
            Assert.Equal(100, Get<RandomGuid>("GUID 100").Split('|').Length);
            Assert.Null(Get<RandomGuid>("guid 0"));
            Assert.Null(Get<RandomGuid>("guid 101"));
            Assert.Null(Get<RandomGuid>("guid five"));
        }

        // a Friday
        private static readonly DateTimeOffset CronNow = new DateTimeOffset(2026, 12, 18, 12, 30, 0, TimeSpan.Zero);

        private static string GetCron(string query)
        {
            return GetTexts(new Cron().GetResult(new Query(query), CronNow));
        }

        [Theory]
        [InlineData("*/5 * * * *", "Every 5 minutes|Next times (UTC)|Fri 2026-12-18 12:35|Fri 2026-12-18 12:40|Fri 2026-12-18 12:45|Fri 2026-12-18 12:50|Fri 2026-12-18 12:55")]
        [InlineData("* * * * *", "Every minute|Next times (UTC)|Fri 2026-12-18 12:31|Fri 2026-12-18 12:32|")]
        [InlineData("*/1 * * * *", "Every minute|")]
        [InlineData("0 9 * * MON-FRI", "At 09:00, on Monday to Friday|Next times (UTC)|Mon 2026-12-21 09:00|Tue 2026-12-22 09:00|Wed 2026-12-23 09:00|Thu 2026-12-24 09:00|Fri 2026-12-25 09:00")]
        [InlineData("0 9 * * 1-5", "At 09:00, on Monday to Friday|")]
        [InlineData("30 9,18 * * *", "At 09:30 and 18:30|Next times (UTC)|Fri 2026-12-18 18:30|Sat 2026-12-19 09:30|Sat 2026-12-19 18:30|")]
        [InlineData("0 * * * *", "At minute 0 of every hour|Next times (UTC)|Fri 2026-12-18 13:00|Fri 2026-12-18 14:00|")]
        [InlineData("0 */2 * * *", "At minute 0 of every 2nd hour|Next times (UTC)|Fri 2026-12-18 14:00|Fri 2026-12-18 16:00|")]
        [InlineData("*/15 9-17 * * *", "Every 15 minutes of hour 9 to 17|Next times (UTC)|Fri 2026-12-18 12:45|Fri 2026-12-18 13:00|")]
        [InlineData("0 0 1 1 *", "At 00:00, on day 1 of the month, in January|Next times (UTC)|Fri 2027-01-01 00:00|Sat 2028-01-01 00:00|")]
        [InlineData("0 0 1 JAN,JUL *", "At 00:00, on day 1 of the month, in January and July|Next times (UTC)|Fri 2027-01-01 00:00|Thu 2027-07-01 00:00|")]
        [InlineData("0 0 1,15 * 5", "At 00:00, on day 1 and 15 of the month or on Friday|Next times (UTC)|Fri 2026-12-25 00:00|Fri 2027-01-01 00:00|Fri 2027-01-08 00:00|Fri 2027-01-15 00:00|Fri 2027-01-22 00:00")]
        [InlineData("0 0 * * 7", "At 00:00, on Sunday|Next times (UTC)|Sun 2026-12-20 00:00|")]
        [InlineData("0 0 * * sun,sat", "At 00:00, on Sunday and Saturday|Next times (UTC)|Sat 2026-12-19 00:00|Sun 2026-12-20 00:00|")]
        [InlineData("0 0 29 2 *", "At 00:00, on day 29 of the month, in February|Next times (UTC)|Tue 2028-02-29 00:00|Sun 2032-02-29 00:00")]
        [InlineData("0 0 30 2 *", "At 00:00, on day 30 of the month, in February|No date has this day and month.")]
        [InlineData("0 0 */2 * *", "At 00:00, on every 2nd day of the month|Next times (UTC)|Sat 2026-12-19 00:00|Mon 2026-12-21 00:00|")]
        [InlineData("@daily", "At 00:00|Next times (UTC)|Sat 2026-12-19 00:00|Sun 2026-12-20 00:00|")]
        [InlineData("@hourly", "At minute 0 of every hour|")]
        [InlineData("cron 0 12 1 1 5", "At 12:00, on day 1 of the month or on Friday, in January|Next times (UTC)|Fri 2027-01-01 12:00|Fri 2027-01-08 12:00|")]
        public void CronExpression(string query, string expected)
        {
            Assert.StartsWith(expected, GetCron(query));
        }

        [Theory]
        [InlineData("1 2 3 4 5")]
        [InlineData("* * * *")]
        [InlineData("* * * * * *")]
        [InlineData("60 * * * *")]
        [InlineData("* 24 * * *")]
        [InlineData("* * 0 * *")]
        [InlineData("* * * 13 *")]
        [InlineData("* * * * 8")]
        [InlineData("a b c d e")]
        [InlineData("*/0 * * * *")]
        [InlineData("5-1 * * * *")]
        [InlineData("3 19 4 -2 7")]
        [InlineData("* * * * mondays")]
        [InlineData("@never")]
        [InlineData("cron")]
        public void TextThatIsNotCronExpression(string query)
        {
            Assert.Null(GetCron(query));
        }

        private static readonly Chinese chinese = new Chinese();

        private static string GetChinese(string query)
        {
            return GetTexts(chinese.GetResult(new Query(query)));
        }

        [Theory]
        [InlineData("ni hao")]
        [InlineData("Ni Hao")]
        [InlineData("ni3 hao3")]
        [InlineData("ni3hao3")]
        [InlineData("nǐ hǎo")]
        [InlineData("nǐhǎo")]
        [InlineData("pinyin nihao")]
        [InlineData("pinyin ni hao")]
        public void ChineseWordByPinyin(string query)
        {
            Assert.StartsWith("你好|nǐ hǎo|hello|hi", GetChinese(query));
        }

        [Fact]
        public void ChineseCharactersOfSyllable()
        {
            // the characters with this syllable, the most frequent one first
            var all = GetChinese("pinyin shi");
            Assert.StartsWith("是|shì|", all);
            Assert.Contains("|时|shí|", all);

            // with a tone, only the characters with this tone
            var second = GetChinese("shi2");
            Assert.StartsWith("时|shí|", second);
            Assert.DoesNotContain("|是|", "|" + second);
            Assert.Equal(second, GetChinese("pinyin shí"));

            // ü is typed as "v" or as "u:"
            Assert.StartsWith("女|nǚ|", GetChinese("pinyin nv3"));
            Assert.StartsWith("女|nǚ|", GetChinese("nu:3"));
            Assert.StartsWith("女|nǚ|", GetChinese("nǚ"));
        }

        [Theory]
        [InlineData("hello in chinese", "你好|nǐ hǎo|hello|hi")]
        [InlineData("Hello in Mandarin", "你好|nǐ hǎo|hello|hi")]
        [InlineData("chinese for hello", "你好|nǐ hǎo|hello|hi")]
        [InlineData("how do you say hello in chinese?", "你好|nǐ hǎo|hello|hi")]
        [InlineData("to eat in chinese", "吃|chī|to eat")]
        [InlineData("eat in chinese", "吃|chī|to eat")]
        [InlineData("water in chinese", "水|shuǐ|water")]
        [InlineData("thank you in chinese", "谢谢|xiè xie|")]
        public void ChineseWordByMeaning(string query, string expected)
        {
            Assert.StartsWith(expected, GetChinese(query));
        }

        [Theory]
        [InlineData("hello world")]
        [InlineData("men")]
        [InlineData("she")]
        [InlineData("nihao")]
        [InlineData("nihaoma")]
        [InlineData("you can run")]
        [InlineData("man made")]
        [InlineData("name date")]
        [InlineData("qwertyuiop in chinese")]
        [InlineData("pinyin xyz")]
        [InlineData("pinyin hello")]
        [InlineData("the quick brown fox")]
        [InlineData("café")]
        [InlineData("привет")]
        [InlineData("5 km in miles")]
        public void TextThatIsNotChineseLookup(string query)
        {
            Assert.Null(GetChinese(query));
        }

        [Theory]
        [InlineData("ni hao ma")]
        [InlineData("Ni Hao Ma")]
        [InlineData("pinyin nihaoma")]
        [InlineData("pinyin nihao ma")]
        public void PinyinOfSeveralWords(string query)
        {
            // the text, its pinyin and the other reading, then a card for each word
            var texts = GetChinese(query);
            Assert.StartsWith("你好吗|nǐhǎo ma|Also: |你号码|你好|nǐ hǎo|hello|hi|吗|ma|", texts);

            // the other words with the pinyin of a word
            Assert.Contains("|Same pinyin: |嘛| |马| |", texts);
        }

        [Theory]
        [InlineData("ni3 hao3 ma5")]
        [InlineData("ni3hao3ma5")]
        [InlineData("nǐ hǎo ma")]
        [InlineData("nǐhǎo ma")]
        public void PinyinOfSeveralWordsWithTones(string query)
        {
            // 号码 is hào mǎ: with the tones it is not a reading
            Assert.StartsWith("你好吗|nǐhǎo ma|你好|nǐ hǎo|hello|hi|吗|ma|", GetChinese(query));
        }

        [Theory]
        [InlineData("wo ai ni", "我爱你|wǒ ài nǐ|")]
        [InlineData("pinyin woaini", "我爱你|wǒ ài nǐ|")]
        [InlineData("wo shi mei guo ren", "我是美国人|wǒ shì Měiguó rén|")]
        [InlineData("ni chi fan le ma", "你吃饭了吗|nǐ chīfàn le ma|")]
        [InlineData("pinyin women qu chifan", "我们去吃饭|wǒmen qù chīfàn|")]
        [InlineData("pinyin wo qu tiananmen", "我去天安门|wǒ qù Tiānānmén|")]
        [InlineData("pinyin lv se de", "绿色的|lǜsè de|")]
        // the last syllable is a particle: 吧 and not the more frequent 把
        [InlineData("wo men zou ba", "我们走吧|wǒmen zǒu ba|")]
        [InlineData("ni ne", "你呢|nǐ ne|")]
        // 会 is also kuài, but rarely
        [InlineData("hen kuai", "很快|hěn kuài|")]
        // the tones are those of one word only
        [InlineData("tai4 gui4 le5", "太贵了|tài guì le|")]
        [InlineData("wo3 bu4 dong3", "我不懂|wǒ bù dǒng|")]
        [InlineData("wo3 xiang3 ni3", "我想你|wǒ xiǎng nǐ|")]
        [InlineData("wǒ yào hē shuǐ", "我要喝水|wǒ yào hē shuǐ|")]
        public void PinyinIsSplitIntoWords(string query, string expected)
        {
            Assert.StartsWith(expected, GetChinese(query));
        }

        [Fact]
        public void PinyinOfWordCanAlsoBeSeveralWords()
        {
            // "wo shi" is the word 卧室, and it is also 我 and 是
            var texts = GetChinese("wo shi");
            Assert.StartsWith("卧室|wò shì|bedroom|", texts);
            Assert.EndsWith("|Also: |我是", texts);

            // no other reading
            Assert.DoesNotContain("Also", GetChinese("ni hao"));

            // 再见 is rare in written text, from which the frequencies are
            Assert.StartsWith("再见|zài jiàn|", GetChinese("zai jian"));
        }

        [Fact]
        public void ChineseTextHasLineOfPinyin()
        {
            Assert.StartsWith("nǐhǎo ma wǒmen qù chī miàn ba|你好|", GetChinese("你好吗？我们去吃面吧"));

            // one word has no such line
            Assert.StartsWith("你好|nǐ hǎo|", GetChinese("你好"));
        }

        private static string GetHelp(string query)
        {
            return TextRenderer.Render(new Engine().GetResults(new Query(query)));
        }

        [Fact]
        public void HelpEntriesWithText()
        {
            Assert.True(new Query("? color").IsHelp);
            Assert.Equal("color", new Query(" ?  color ").HelpFilter);
            Assert.Equal("guid", new Query("Help guid").HelpFilter);
            Assert.Null(new Query("?").HelpFilter);
            Assert.Null(new Query("help").HelpFilter);
            Assert.False(new Query("?color").IsHelp);
            Assert.False(new Query("helpful").IsHelp);

            // every entry of the processors with "color" in their names, and the entries of the others with the text
            var help = GetHelp("? color");
            Assert.Contains("#FFC0CB\tHex color", help);
            Assert.Contains("rgb 23 145 175\tRGB", help);
            Assert.Contains("#fff on #777\tContrast ratio of two colors (WCAG)", help);
            Assert.DoesNotContain("15% of 80", help);
            Assert.DoesNotContain("guid", help);

            // a section header is kept with the entries of its section
            help = GetHelp("? mph");
            Assert.Equal("Speed" + Environment.NewLine + "60 mph" + Environment.NewLine + "10 km/s in mph", help);

            // a section header with the text keeps its section
            help = GetHelp("help volume");
            Assert.Contains("Volume" + Environment.NewLine + "5 gallons in m3" + Environment.NewLine + "3 tsp in tbsp", help);
            Assert.DoesNotContain("60 mph", help);

            Assert.Equal("", GetHelp("? zzzzqqqq"));
            Assert.Contains("15% of 80", GetHelp("?"));
        }
    }
}
