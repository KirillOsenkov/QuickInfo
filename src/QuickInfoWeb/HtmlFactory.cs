using System;
using System.Linq;
using System.Text;

namespace QuickInfo
{
    public class HtmlFactory
    {
        /// <summary>
        /// Encodes text for element content and for an attribute value in double quotes.
        /// </summary>
        public static string Escape(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return text;
            }

            return text
                .Replace("&", "&amp;")
                .Replace("<", "&lt;")
                .Replace(">", "&gt;")
                .Replace("\"", "&quot;")
                .Replace("'", "&#39;");
        }

        /// <summary>
        /// Encodes text for a JavaScript string literal.
        /// </summary>
        public static string JsEscape(string text)
        {
            var sb = new StringBuilder(text.Length);
            foreach (char c in text)
            {
                switch (c)
                {
                    case '\\':
                        sb.Append("\\\\");
                        break;
                    case '"':
                        sb.Append("\\\"");
                        break;
                    case '\'':
                        sb.Append("\\'");
                        break;
                    case '\n':
                        sb.Append("\\n");
                        break;
                    case '\r':
                        sb.Append("\\r");
                        break;
                    case '\u2028':
                        sb.Append("\\u2028");
                        break;
                    case '\u2029':
                        sb.Append("\\u2029");
                        break;
                    default:
                        sb.Append(c);
                        break;
                }
            }

            return sb.ToString();
        }

        /// <summary>
        /// Encodes text for the query of an address. The page decodes it with decodeURIComponent,
        /// so a space is encoded as %20 and not as "+".
        /// </summary>
        public static string UrlEncode(string text)
        {
            return Uri.EscapeDataString(text);
        }

        public static string EscapeAttributeValue(string text)
        {
            return Escape(text);
        }

        public static string HelpTable(params (string link, string description)[] links)
        {
            return Table(links.Select(l => Row(SearchLink(l.link), l.description)).ToArray());
        }

        public static string NameValueTable(params (string key, string value)[] rows)
        {
            return Table(rows.Select(r => Row(Gray(r.key), r.value)).ToArray());
        }

        public static string Table(params string[] rows)
        {
            if (rows == null || rows.Length == 0)
            {
                return null;
            }

            var sb = new StringBuilder();
            sb.AppendLine(TableStart());
            foreach (var row in rows)
            {
                sb.AppendLine(row);
            }

            sb.AppendLine("</table>");
            return sb.ToString();
        }

        public static string Row(string name, string value)
        {
            return Tr(Td(Gray(name)), Td(value));
        }

        public static string TableStart(string tableClass = "", string tableStyle = "")
        {
            return TagStart("table", tableClass, tableStyle);
        }

        public static string TagStart(string tag, string tagClass = "", string tagStyle = "", params (string, string)[] attributes)
        {
            tagClass = WrapInAttribute("class", tagClass);
            tagStyle = WrapInAttribute("style", tagStyle);
            string attributeList = "";
            if (attributes != null && attributes.Length > 0)
            {
                attributeList = " " + string.Join(' ', attributes.Select(pair => pair.Item1 + "=\"" + EscapeAttributeValue(pair.Item2) + "\""));
            }

            return $"<{tag}{tagClass}{tagStyle}{attributeList}>";
        }

        public static string TagEnd(string tag)
        {
            return $"</{tag}>";
        }

        public static string WrapInAttribute(string attributeName, string attributeValue)
        {
            if (string.IsNullOrEmpty(attributeValue))
            {
                return attributeValue;
            }

            return $" {attributeName}=\"{EscapeAttributeValue(attributeValue)}\"";
        }

        public static string Tr(params string[] td)
        {
            return "<tr>" + string.Concat(td) + "</tr>";
        }

        public static string Td(string s, string attributes = null)
        {
            if (attributes == null)
            {
                return "<td>" + s + "</td>";
            }
            else
            {
                return "<td " + attributes + ">" + s + "</td>";
            }
        }

        public static string Th(string s, string attributes = null)
        {
            if (attributes == null)
            {
                return "<th>" + s + "</th>";
            }
            else
            {
                return "<th " + attributes + ">" + s + "</th>";
            }
        }

        public static string Gray(string src)
        {
            return DivClass(src, "gray");
        }

        public static string Fixed(string src)
        {
            return DivClass(src, "fixed");
        }

        public static string Img(string src)
        {
            return Tag(null, "img", Attribute("src", src));
        }

        public static string H1(string content, params string[] attributes)
        {
            return Tag(content, "h1", attributes);
        }

        public static string SearchLink(string content)
        {
            return SearchLink(content, content);
        }

        public static string SearchLink(string content, string hyperlink)
        {
            var href = Attribute("href", "?" + UrlEncode(hyperlink));
            var onclick = Attribute("onclick", "searchFor(\"" + JsEscape(hyperlink) + "\");return false;");
            return Tag(content, "a", href, onclick);
        }

        public static string A(string content, string hyperlink, string target = "_blank")
        {
            return Tag(content, "a", Attribute("href", hyperlink), Attribute("target", target));
        }

        public static string A(string hyperlink, string target = "_blank")
        {
            return Tag(hyperlink, "a", Attribute("href", hyperlink), Attribute("target", target));
        }

        public static string Div(string content, params string[] attributes)
        {
            return Tag(content, "div", attributes);
        }

        public static string DivClass(string content, string className)
        {
            return Div(content, "class=\"" + className + "\"");
        }

        public static string SpanStyle(string text, string style = null)
        {
            if (style == null)
            {
                return text;
            }

            return Tag(text, "span", "style=\"" + style + "\"");
        }

        public static string SectionHeader(string title)
        {
            return DivClass(title, "sectionHeader");
        }

        public static string Attribute(string name, object value)
        {
            return name + "=\"" + Escape(Convert.ToString(value)) + "\"";
        }

        public static string Tag(string content, string tag, params string[] attributes)
        {
            var sb = new StringBuilder();
            sb.Append("<");
            sb.Append(tag);
            if (attributes != null && attributes.Length > 0)
            {
                foreach (var attribute in attributes)
                {
                    sb.Append(" ");
                    sb.Append(attribute);
                }
            }

            if (content == null)
            {
                sb.Append(" />");
            }
            else
            {
                sb.Append(">");
                sb.Append(content);
                sb.Append("</");
                sb.Append(tag);
                sb.Append(">");
            }

            return sb.ToString();
        }
    }
}
