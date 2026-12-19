using System;
using System.Collections.Generic;
using System.Linq;

namespace QuickInfo
{
    /// <summary>
    /// Keeps the entries of a help answer that have a text: "? color" displays the rows of the
    /// help tables with "color" in the example or in the description.
    /// </summary>
    public static class HelpFilter
    {
        /// <summary>
        /// Returns the help answer of a processor with only the table rows that have the text,
        /// or null if no row has it. A section header is kept if a row of its section is kept;
        /// if the header itself has the text, its whole section is kept.
        /// </summary>
        public static object Apply(object help, string text)
        {
            switch (help)
            {
                case Node node when node.Kind == NodeKinds.Table:
                    return FilterTable(node, text);

                case Node node when node.List != null:
                    var children = FilterList(node.List, text);
                    if (children.Count == 0)
                    {
                        return null;
                    }

                    return Copy(node, children);

                case Node node:
                    return Contains(node.Text, text) ? node : null;

                case string s:
                    return Contains(s, text) ? s : null;

                case IEnumerable<object> list:
                    var items = FilterList(list, text);
                    return items.Count == 0 ? null : items;

                default:
                    return null;
            }
        }

        private static List<object> FilterList(IEnumerable<object> list, string text)
        {
            var result = new List<object>();
            object pendingHeader = null;
            bool keepSection = false;

            foreach (var item in list)
            {
                if (item is Node header && header.Style == NodeStyles.SectionHeader)
                {
                    // added when the first entry of its section is kept
                    pendingHeader = header;
                    keepSection = Contains(header.Text, text);
                    continue;
                }

                var kept = keepSection ? item : Apply(item, text);
                if (kept == null)
                {
                    continue;
                }

                if (pendingHeader != null)
                {
                    result.Add(pendingHeader);
                    pendingHeader = null;
                }

                result.Add(kept);
            }

            return result;
        }

        private static object FilterTable(Node table, string text)
        {
            var rows = table.List.Where(row => Contains(GetText(row), text)).ToList();
            return rows.Count == 0 ? null : Copy(table, rows);
        }

        private static Node Copy(Node node, List<object> children)
        {
            return new Node
            {
                Kind = node.Kind,
                Style = node.Style,
                Text = node.Text,
                List = children
            };
        }

        private static string GetText(object item)
        {
            switch (item)
            {
                case string s:
                    return s;
                case Node node when node.List != null:
                    return string.Join(" ", node.List.Select(GetText));
                case Node node:
                    return node.Text ?? "";
                case IEnumerable<object> list:
                    return string.Join(" ", list.Select(GetText));
                default:
                    return "";
            }
        }

        private static bool Contains(string value, string text)
        {
            return value != null && value.IndexOf(text, StringComparison.OrdinalIgnoreCase) != -1;
        }
    }
}
