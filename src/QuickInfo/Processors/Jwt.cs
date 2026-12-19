using System;
using System.Collections.Generic;
using System.Globalization;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using static QuickInfo.NodeFactory;

namespace QuickInfo
{
    /// <summary>
    /// Displays the header and the payload of a JSON Web Token. The signature is not verified.
    /// The web page decodes a token itself (see getTokenHtml in scripts.js) and does not send
    /// the query, so that a token is not sent over the network. This class answers the query
    /// for the API and the console.
    /// </summary>
    [Processor("JSON Web Token", Order = 10)]
    public class Jwt : IProcessor
    {
        // the claims whose value is a time in seconds since 1970
        private static readonly (string claim, string label)[] timeClaims =
        {
            ("iat", "Issued at:"),
            ("nbf", "Not valid before:"),
            ("exp", "Expires:"),
        };

        public object GetResult(Query query)
        {
            if (query.IsHelp)
            {
                return HelpTable(
                    ("eyJhbGciOiJIUzI1NiJ9.eyJzdWIiOiIxMjMiLCJleHAiOjE3MDAwMDAwMDB9.c2ln", "Decode a JSON Web Token (the web page decodes it in the browser)"));
            }

            return GetResult(query.OriginalInputTrim, DateTimeOffset.UtcNow);
        }

        public static object GetResult(string input, DateTimeOffset now)
        {
            // The header is a JSON object, and the Base64 text of {" is eyJ.
            if (!input.StartsWith("eyJ", StringComparison.Ordinal))
            {
                return null;
            }

            var parts = input.Split('.');
            if (parts.Length != 3)
            {
                return null;
            }

            var header = TryParse(parts[0]);
            var payload = TryParse(parts[1]);
            if (header == null || payload == null)
            {
                return null;
            }

            var result = new List<object>
            {
                SectionHeader("Header"),
                Preformatted(header.ToString(Formatting.Indented).NormalizeLineBreaks()),
                SectionHeader("Payload"),
                Preformatted(payload.ToString(Formatting.Indented).NormalizeLineBreaks())
            };

            var times = new List<(string, string)>();
            foreach (var (claim, label) in timeClaims)
            {
                var value = payload[claim];
                if (value != null &&
                    (value.Type == JTokenType.Integer || value.Type == JTokenType.Float) &&
                    DateAndTime.TryGetUnixTime((double)value, out var time))
                {
                    var text = DateAndTime.ToIsoString(time);
                    if (claim == "exp")
                    {
                        text += time <= now ? " (expired)" : " (not expired)";
                    }

                    times.Add((label, text));
                }
            }

            if (times.Count > 0)
            {
                result.Add(NameValueTable(null, right => right.Style = NodeStyles.Fixed, times.ToArray()));
            }

            result.Add(Label("The signature is not verified."));

            return result;
        }

        private static JObject TryParse(string base64)
        {
            var bytes = Base64.TryDecode(base64);
            if (bytes == null)
            {
                return null;
            }

            var json = Base64.TryGetText(bytes);
            if (json == null)
            {
                return null;
            }

            try
            {
                var settings = new JsonLoadSettings();
                using (var reader = new JsonTextReader(new System.IO.StringReader(json)) { DateParseHandling = DateParseHandling.None, MaxDepth = 32 })
                {
                    var token = JToken.ReadFrom(reader, settings);

                    // only whitespace can follow the object
                    while (reader.Read())
                    {
                        if (reader.TokenType != JsonToken.Comment)
                        {
                            return null;
                        }
                    }

                    return token as JObject;
                }
            }
            catch (JsonException)
            {
                return null;
            }
        }
    }
}
