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
        private static readonly HttpClient httpClient = new HttpClient();

        private static readonly TimeSpan cacheDuration = TimeSpan.FromDays(1);
        private static readonly TimeSpan retryAfterFailure = TimeSpan.FromMinutes(5);
        private static readonly char[] wordSeparators = { ' ', '.', '-', '(', ')' };

        // The instance and the time of the next download are written inside the lock, in this order.
        private static readonly object cacheLock = new object();
        private static volatile ExchangeRates instance;
        private static long nextDownloadTicks;

        public static ExchangeRates Instance
        {
            get
            {
                var current = instance;
                if (current != null && DateTime.UtcNow.Ticks < System.Threading.Interlocked.Read(ref nextDownloadTicks))
                {
                    return current;
                }

                lock (cacheLock)
                {
                    // Another thread can have finished the download while this one was at the lock.
                    if (instance != null && DateTime.UtcNow.Ticks < nextDownloadTicks)
                    {
                        return instance;
                    }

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

                    return instance;
                }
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

            // A part of a word is not a match: "km" is not "KMF", and "ron" is not "Danish Krone".
            rate = Rates.Values.FirstOrDefault(r =>
                r != null &&
                (string.Equals(r.code, currency, StringComparison.OrdinalIgnoreCase) ||
                 (currency.Length >= 3 &&
                  r.name != null &&
                  r.name.Split(wordSeparators, StringSplitOptions.RemoveEmptyEntries)
                      .Any(word => string.Equals(word, currency, StringComparison.OrdinalIgnoreCase)))));

            return rate;
        }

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
                            ("150 EUR in USD", "")
                        )
                    }
                };
            }

            var list = query.OriginalInputTrim.SplitIntoWords();

            if (list != null && list.Count == 4)
            {
                var culture = CultureInfo.InvariantCulture;
                if (!double.TryParse(list[0], NumberStyles.Float | NumberStyles.AllowThousands, culture, out double firstNumber))
                {
                    return null;
                }

                var keyword = list[2];

                if (string.Equals(keyword, "in", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(keyword, "to", StringComparison.OrdinalIgnoreCase))
                {
                    string unit = list[1];
                    string tounit = list[3];
                    var result = Convert(unit, tounit, firstNumber);
                    if (result != 0.0)
                    {
                        return FixedParagraph($"{firstNumber.ToString(culture)} {unit} = {result.ToString("n2", culture)} {tounit}");
                    }
                }
            }

            return null;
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
            if (string.Equals(from, PrimaryRate, StringComparison.OrdinalIgnoreCase))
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
            if (string.Equals(to, PrimaryRate, StringComparison.OrdinalIgnoreCase))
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
