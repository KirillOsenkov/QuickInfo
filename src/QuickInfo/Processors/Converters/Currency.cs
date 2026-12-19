using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using Newtonsoft.Json;
using static QuickInfo.NodeFactory;

namespace QuickInfo
{
    public class ExchangeRates
    {
        private const string Endpoint = @"https://www.floatrates.com/daily/usd.json";
        // A query waits for the first download of the rates, so the download does not take longer than this.
        private static readonly HttpClient httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };

        private static readonly TimeSpan cacheDuration = TimeSpan.FromDays(1);
        private static readonly TimeSpan retryAfterFailure = TimeSpan.FromMinutes(5);
        private static readonly char[] wordSeparators = { ' ', '.', '-', '(', ')' };

        // The instance and the time of the next download are written inside the lock, in this order.
        private static readonly object cacheLock = new object();
        private static volatile ExchangeRates instance;
        private static long nextDownloadTicks;

        // 1 while the rates are downloaded again in the background
        private static int isDownloading;

        /// <summary>
        /// The rates of the last download. The first call downloads them, for 5 seconds at most.
        /// Later calls return at once: when the rates are a day old, they are downloaded again
        /// in the background and the old rates are returned until the new ones are there.
        /// </summary>
        public static ExchangeRates Instance
        {
            get
            {
                var current = instance;
                if (current != null)
                {
                    if (DateTime.UtcNow.Ticks >= System.Threading.Interlocked.Read(ref nextDownloadTicks) &&
                        System.Threading.Interlocked.CompareExchange(ref isDownloading, 1, 0) == 0)
                    {
                        System.Threading.Tasks.Task.Run(() =>
                        {
                            try
                            {
                                lock (cacheLock)
                                {
                                    Download();
                                }
                            }
                            finally
                            {
                                System.Threading.Interlocked.Exchange(ref isDownloading, 0);
                            }
                        });
                    }

                    return current;
                }

                lock (cacheLock)
                {
                    // Another thread can have finished the download while this one was at the lock.
                    if (instance == null)
                    {
                        Download();
                    }

                    return instance;
                }
            }
        }

        // called inside the lock
        private static void Download()
        {
            ExchangeRates downloaded = null;
            try
            {
                string json = httpClient.GetStringAsync(Endpoint).Result;
                var rates = JsonConvert.DeserializeObject<Dictionary<string, ExchangeRate>>(json);
                if (rates != null && rates.Count > 0)
                {
                    downloaded = new ExchangeRates(rates);
                }
            }
            catch
            {
            }

            if (downloaded != null)
            {
                instance = downloaded;
                System.Threading.Interlocked.Exchange(ref nextDownloadTicks, (DateTime.UtcNow + cacheDuration).Ticks);
            }
            else
            {
                // The download failed: the previous rates are still used,
                // and the download is repeated after a few minutes.
                if (instance == null)
                {
                    instance = new ExchangeRates();
                }

                System.Threading.Interlocked.Exchange(ref nextDownloadTicks, (DateTime.UtcNow + retryAfterFailure).Ticks);
            }
        }

        public ExchangeRates()
        {
        }

        public ExchangeRates(IDictionary<string, ExchangeRate> rates)
        {
            // The keys of the feed are lower-case currency codes, and codes are typed in upper case.
            Rates = new Dictionary<string, ExchangeRate>(rates, StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Finds a currency by its code ("EUR"), or by a whole word of its name ("euro", "krone").
        /// Returns null if there is no such currency.
        /// </summary>
        public ExchangeRate Get(string currency)
        {
            if (string.IsNullOrEmpty(currency))
            {
                return null;
            }

            if (Rates.TryGetValue(currency, out var rate))
            {
                return rate;
            }

            // "rupees" and "rupee" are the Indian rupee, although other currencies have the word in their names.
            if (commonNames.TryGetValue(currency, out var code) && Rates.TryGetValue(code, out rate))
            {
                return rate;
            }

            rate = FindByWordOfName(currency);

            // the plural: "kronor" is not found, "rands" is
            if (rate == null && currency.Length >= 4 && currency.EndsWith("s", StringComparison.OrdinalIgnoreCase))
            {
                rate = FindByWordOfName(currency.Substring(0, currency.Length - 1));
            }

            return rate;
        }

        private ExchangeRate FindByWordOfName(string currency)
        {
            // A part of a word is not a match: "km" is not "KMF", and "ron" is not "Danish Krone".
            return Rates.Values.FirstOrDefault(r =>
                r != null &&
                (string.Equals(r.code, currency, StringComparison.OrdinalIgnoreCase) ||
                 (currency.Length >= 3 &&
                  r.name != null &&
                  r.name.Split(wordSeparators, StringSplitOptions.RemoveEmptyEntries)
                      .Any(word => string.Equals(word, currency, StringComparison.OrdinalIgnoreCase)))));
        }

        /// <summary>
        /// Returns the code of the currency that a common name stands for ("dollars" is USD),
        /// or null if the text is not one of these names.
        /// </summary>
        public static string GetCodeOfCommonName(string name)
        {
            commonNames.TryGetValue(name, out var code);
            return code;
        }

        // A name that several currencies share stands for the most traded one of them.
        private static readonly Dictionary<string, string> commonNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["dollar"] = "USD",
            ["dollars"] = "USD",
            ["bucks"] = "USD",
            ["euro"] = "EUR",
            ["euros"] = "EUR",
            ["pound"] = "GBP",
            ["pounds"] = "GBP",
            ["sterling"] = "GBP",
            ["yen"] = "JPY",
            ["yuan"] = "CNY",
            ["renminbi"] = "CNY",
            // the usual abbreviation of renminbi; the code of the currency is CNY
            ["rmb"] = "CNY",
            ["rupee"] = "INR",
            ["rupees"] = "INR",
            ["ruble"] = "RUB",
            ["rubles"] = "RUB",
            ["rouble"] = "RUB",
            ["roubles"] = "RUB",
            ["franc"] = "CHF",
            ["francs"] = "CHF",
            ["peso"] = "MXN",
            ["pesos"] = "MXN",
            ["won"] = "KRW",
            ["dirham"] = "AED",
            ["dirhams"] = "AED",
            ["shekel"] = "ILS",
            ["shekels"] = "ILS",
            ["real"] = "BRL",
            ["reais"] = "BRL",
            ["rand"] = "ZAR",
            ["lira"] = "TRY",
            ["zloty"] = "PLN",
            ["hryvnia"] = "UAH",
            ["baht"] = "THB",
            ["krona"] = "SEK",
            ["kronor"] = "SEK",
        };

        public Dictionary<string, ExchangeRate> Rates { get; private set; } = new Dictionary<string, ExchangeRate>(StringComparer.OrdinalIgnoreCase);
    }

    public class ExchangeRate
    {
        public string code { get; set; }
        public string alphaCode { get; set; }
        public string numericCode { get; set; }
        public string name { get; set; }
        public float rate { get; set; }
        public DateTime date { get; set; }
        public float inverseRate { get; set; }
    }

    [Processor("Currency", Order = 10)]
    public class Currency : IProcessor
    {
        public object GetResult(Query query)
        {
            if (query.IsHelp)
            {
                return new Node
                {
                    List = new List<object>
                    {
                        SectionHeader("Currency converter"),
                        HelpTable
                        (
                            ("150 EUR in USD", ""),
                            ("100 rupees in dollars", "")
                        )
                    }
                };
            }

            // The rates are downloaded only if the query has the form of a currency conversion.
            if (TryParse(query.OriginalInputTrim, out double value, out string from, out string to))
            {
                return GetResult(ExchangeRates.Instance, value, from, to);
            }

            return null;
        }

        /// <summary>
        /// Reads "952 AED in USD", "AED 952 in USD" or "100 rupees to dollars". Returns true for any
        /// two words of three or more letters, whether they are currencies or not: "30 ounces to grams".
        /// </summary>
        public static bool TryParse(string input, out double value, out string from, out string to)
        {
            value = 0;
            from = null;
            to = null;

            var list = input.SplitIntoWords();
            if (list.Count != 4)
            {
                return false;
            }

            var culture = CultureInfo.InvariantCulture;
            var numberStyles = NumberStyles.Float | NumberStyles.AllowThousands;

            // the number is before the currency or after it
            from = list[1];
            if (!double.TryParse(list[0], numberStyles, culture, out value))
            {
                from = list[0];
                if (!double.TryParse(list[1], numberStyles, culture, out value))
                {
                    return false;
                }
            }

            var keyword = list[2];
            if (!string.Equals(keyword, "in", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(keyword, "to", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            to = list[3];
            return CanBeCurrency(from) && CanBeCurrency(to);
        }

        public static object GetResult(ExchangeRates rates, double value, string from, string to)
        {
            var result = Convert(rates, from, to, value);
            if (result == 0.0)
            {
                return null;
            }

            var culture = CultureInfo.InvariantCulture;
            var answer = FixedParagraph($"{value.ToString(culture)} {GetCode(rates, from)} = {result.ToString("n2", culture)} {GetCode(rates, to)}");

            // the day of the rates; of the older rate, if the two currencies have rates of different days
            var date = GetDate(rates, from);
            var toDate = GetDate(rates, to);
            if (date == null || (toDate != null && toDate < date))
            {
                date = toDate;
            }

            if (date == null)
            {
                return answer;
            }

            return new object[]
            {
                answer,
                Label("Exchange rate of " + date.Value.ToString("yyyy-MM-dd", culture))
            };
        }

        private static DateTime? GetDate(ExchangeRates rates, string currency)
        {
            if (IsPrimary(currency))
            {
                return null;
            }

            var date = rates.Get(currency)?.date;
            return date == null || date.Value == default(DateTime) ? (DateTime?)null : date.Value.Date;
        }

        /// <summary>
        /// Returns the code of a currency that is given by its code or by its name: "EUR" for "euro".
        /// </summary>
        private static string GetCode(ExchangeRates rates, string currency)
        {
            if (IsPrimary(currency))
            {
                return PrimaryRate;
            }

            return rates.Get(currency)?.code ?? currency;
        }

        private static bool IsPrimary(string currency)
        {
            return string.Equals(currency, PrimaryRate, StringComparison.OrdinalIgnoreCase) ||
                ExchangeRates.GetCodeOfCommonName(currency) == PrimaryRate;
        }

        /// <summary>
        /// Returns 0 if one of the two currencies is not known.
        /// </summary>
        public static double Convert(string from, string to, double value)
        {
            // The rates are downloaded only if both texts can be currencies: every query
            // of four words with "in" or "to", such as "5 miles in km", is examined here.
            if (!CanBeCurrency(from) || !CanBeCurrency(to))
            {
                return 0;
            }

            return Convert(ExchangeRates.Instance, from, to, value);
        }

        public static double Convert(ExchangeRates rates, string from, string to, double value)
        {
            var rate = GetRate(rates, from, to);
            return rate * value;
        }

        private static bool CanBeCurrency(string text)
        {
            return text.Length >= 3 && text.All(char.IsLetter);
        }

        private static double GetRate(ExchangeRates rates, string from, string to)
        {
            var rateTo = GetRateToPrimary(rates, from);
            if (rateTo == 0)
            {
                return 0;
            }

            var rateFrom = GetRateFromPrimary(rates, to);
            if (rateFrom == 0)
            {
                return 0;
            }

            return rateTo * rateFrom;
        }

        private const string PrimaryRate = "USD";

        private static double GetRateToPrimary(ExchangeRates rates, string from)
        {
            if (IsPrimary(from))
            {
                return 1.0;
            }

            var rate = rates.Get(from);
            if (rate == null)
            {
                // An unknown currency is not converted as if it were the primary currency.
                return 0.0;
            }

            return rate.inverseRate;
        }

        private static double GetRateFromPrimary(ExchangeRates rates, string to)
        {
            if (IsPrimary(to))
            {
                return 1.0;
            }

            var rate = rates.Get(to);
            if (rate == null)
            {
                return 0.0;
            }

            return rate.rate;
        }
    }
}
