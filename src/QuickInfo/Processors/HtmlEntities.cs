using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;
using static QuickInfo.NodeFactory;

namespace QuickInfo
{
    /// <summary>
    /// "&amp;quot;" is the character ", "a &amp;lt; b" is decoded, and "html entities" lists the common entities.
    /// </summary>
    [Processor("HTML entity", Order = 20)]
    public class HtmlEntities : IProcessor
    {
        private static readonly HashSet<string> tableTriggers = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "html entities",
            "html entity",
            "html escapes",
            "html escape",
            "entities",
            "html"
        };

        // a named entity, or a code point in decimal or in hex
        private static readonly Regex entity = new Regex(@"&(?:[a-z][a-z0-9]{1,30}|#\d{1,7}|#x[0-9a-f]{1,6});", RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private static readonly (string name, string description)[] commonEntities =
        {
            ("amp", "ampersand"),
            ("lt", "less than"),
            ("gt", "greater than"),
            ("quot", "quotation mark"),
            ("apos", "apostrophe"),
            ("nbsp", "no-break space"),
            ("copy", "copyright"),
            ("reg", "registered"),
            ("trade", "trade mark"),
            ("hellip", "ellipsis"),
            ("mdash", "em dash"),
            ("ndash", "en dash"),
            ("lsquo", "left single quotation mark"),
            ("rsquo", "right single quotation mark"),
            ("ldquo", "left double quotation mark"),
            ("rdquo", "right double quotation mark"),
            ("laquo", "left angle quotation mark"),
            ("raquo", "right angle quotation mark"),
            ("bull", "bullet"),
            ("middot", "middle dot"),
            ("deg", "degree"),
            ("plusmn", "plus-minus"),
            ("times", "multiplication"),
            ("divide", "division"),
            ("minus", "minus"),
            ("ne", "not equal"),
            ("le", "less than or equal"),
            ("ge", "greater than or equal"),
            ("asymp", "almost equal"),
            ("infin", "infinity"),
            ("micro", "micro"),
            ("frac12", "one half"),
            ("frac14", "one quarter"),
            ("frac34", "three quarters"),
            ("sup2", "superscript two"),
            ("euro", "euro"),
            ("pound", "pound"),
            ("yen", "yen"),
            ("cent", "cent"),
            ("sect", "section"),
            ("para", "paragraph"),
            ("dagger", "dagger"),
            ("larr", "left arrow"),
            ("rarr", "right arrow"),
            ("uarr", "up arrow"),
            ("darr", "down arrow"),
            ("harr", "left right arrow"),
            ("hearts", "heart"),
            ("shy", "soft hyphen"),
            ("zwj", "zero width joiner"),
        };

        // the characters of the entities above, and the name of the entity of each
        private static readonly Lazy<Dictionary<int, string>> entityNames = new Lazy<Dictionary<int, string>>(() =>
        {
            var result = new Dictionary<int, string>();
            foreach (var (name, _) in commonEntities)
            {
                var text = Decode("&" + name + ";");
                if (text.Length == 1 && !result.ContainsKey(text[0]))
                {
                    result.Add(text[0], name);
                }
            }

            return result;
        });

        public object GetResult(Query query)
        {
            if (query.IsHelp)
            {
                return HelpTable(
                    ("&quot;", "Character of an HTML entity"),
                    ("html entities", "Table of HTML entities"));
            }

            var input = query.OriginalInputTrim;
            if (tableTriggers.Contains(input))
            {
                return Table();
            }

            if (input.Length > 2048 || input.IndexOf('&') == -1 || !entity.IsMatch(input))
            {
                return null;
            }

            var decoded = Decode(input);
            if (decoded == input)
            {
                return null;
            }

            var result = new List<object>
            {
                Label("HTML decoded:"),
                FixedParagraph(decoded)
            };

            // one entity alone: its code point as well
            if (entity.Match(input).Length == input.Length)
            {
                var codePoints = decoded.EnumerateCodePoints();
                if (codePoints.Length == 1)
                {
                    result.Add(SearchLink("U+" + codePoints[0].ToString("X4")));
                }
            }

            return result;
        }

        /// <summary>
        /// Returns the name of the HTML entity of a character ("lt" for U+003C), or null if the
        /// character has no entity in the table of common entities.
        /// </summary>
        public static string GetEntityName(int codePoint)
        {
            entityNames.Value.TryGetValue(codePoint, out var name);
            return name;
        }

        private static string Decode(string text)
        {
            // WebUtility has the entities of HTML 4, and &apos; is an entity of XML and HTML 5.
            return WebUtility.HtmlDecode(text.Replace("&apos;", "'"));
        }

        private static object Table()
        {
            var rows = new List<object>();
            foreach (var (name, description) in commonEntities)
            {
                var text = "&" + name + ";";
                var character = Decode(text);
                rows.Add(new Node
                {
                    Kind = NodeKinds.Row,
                    List = new object[]
                    {
                        new Node { Kind = NodeKinds.Cell, Style = NodeStyles.Fixed, Text = text, SearchLink = text },
                        new Node { Kind = NodeKinds.Cell, Text = char.IsWhiteSpace(character, 0) || char.GetUnicodeCategory(character, 0) == System.Globalization.UnicodeCategory.Format ? "" : character },
                        new Node { Kind = NodeKinds.Cell, Style = NodeStyles.Fixed, Text = "&#" + ((int)character[0]).ToString() + ";" },
                        new Node { Kind = NodeKinds.Cell, Style = NodeStyles.Label, Text = description },
                    }
                });
            }

            return new Node
            {
                Kind = NodeKinds.Table,
                List = rows
            };
        }
    }
}
