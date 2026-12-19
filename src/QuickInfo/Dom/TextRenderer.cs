using System;
using System.Collections.Generic;
using System.Linq;

namespace QuickInfo
{
    /// <summary>
    /// Renders results as plain text, for a console and for the text format of the web API.
    /// A paragraph is a line, a row of a table is a line with its cells separated by tabs,
    /// and the results of two processors are separated by an empty line.
    /// </summary>
    public static class TextRenderer
    {
        /// <summary>
        /// Renders the results of all processors for a query.
        /// </summary>
        public static string Render(IEnumerable<(string processorName, object resultNode)> results)
        {
            return string.Join(
                Environment.NewLine + Environment.NewLine,
                results.Select(r => Render(r.resultNode)).Where(text => text.Length > 0));
        }

        /// <summary>
        /// Renders the result of one processor. The text has no line break at the end.
        /// </summary>
        public static string Render(object result)
        {
            var lines = new List<string>();
            Render(result, lines);

            // no empty lines at the start and at the end
            int start = 0;
            int end = lines.Count;
            while (start < end && lines[start].Length == 0)
            {
                start++;
            }

            while (end > start && lines[end - 1].Length == 0)
            {
                end--;
            }

            return string.Join(Environment.NewLine, lines.Skip(start).Take(end - start));
        }

        private static void Render(object item, List<string> lines)
        {
            switch (item)
            {
                case string text:
                    AddText(text, lines);
                    break;
                case Node node:
                    RenderNode(node, lines);
                    break;
                case IEnumerable<object> list:
                    RenderList(list, lines);
                    break;
            }
        }

        private static void RenderNode(Node node, List<string> lines)
        {
            if (IsSwatch(node))
            {
                // a rectangle of a color has no text form
                return;
            }

            var list = node.List;
            if (list == null)
            {
                AddText(GetText(node), lines);
                return;
            }

            if (node.Kind == NodeKinds.Table)
            {
                foreach (var row in list)
                {
                    var line = GetInlineText(row, "\t");
                    if (line.Length > 0)
                    {
                        lines.Add(line);
                    }
                }

                return;
            }

            if (node.Kind == NodeKinds.Row)
            {
                lines.Add(GetInlineText(node, "\t"));
                return;
            }

            if (node.Style == NodeStyles.Card)
            {
                // a card is separated from the text before it
                if (lines.Count > 0 && lines[lines.Count - 1].Length > 0)
                {
                    lines.Add("");
                }

                AddText(node.Text, lines);
            }

            RenderList(list, lines);

            if (node.Style == NodeStyles.Card)
            {
                lines.Add("");
            }
        }

        private static void RenderList(IEnumerable<object> list, List<string> lines)
        {
            foreach (var item in list)
            {
                Render(item, lines);
            }
        }

        private static void AddText(string text, List<string> lines)
        {
            if (string.IsNullOrEmpty(text))
            {
                return;
            }

            lines.AddRange(text.NormalizeLineBreaks().Split('\n'));
        }

        private static bool IsSwatch(Node node)
        {
            return node.Style == NodeStyles.ColorSwatchLarge || node.Style == NodeStyles.ColorSwatchSmall;
        }

        private static string GetText(Node node)
        {
            var text = node.Text;

            // the address of a link whose text is not the address
            if (node.Link != null && node.Link != text)
            {
                return string.IsNullOrEmpty(text) ? node.Link : text + " (" + node.Link + ")";
            }

            return text;
        }

        /// <summary>
        /// The texts of a node and of the nodes inside it on one line.
        /// </summary>
        private static string GetInlineText(object item, string separator)
        {
            switch (item)
            {
                case string text:
                    return text.NormalizeLineBreaks().Replace("\n", " ");
                case Node node when IsSwatch(node):
                    return "";
                case Node node when node.List != null:
                    return JoinInline(node.List, separator);
                case Node node:
                    return (GetText(node) ?? "").NormalizeLineBreaks().Replace("\n", " ");
                case IEnumerable<object> list:
                    return JoinInline(list, separator);
                default:
                    return "";
            }
        }

        private static string JoinInline(IEnumerable<object> list, string separator)
        {
            // the cells of a row are separated by tabs, and the parts of a cell by spaces
            // a part that is only a space separates two links on a page
            return string.Join(separator, list.Select(child => GetInlineText(child, " ")).Where(text => !string.IsNullOrWhiteSpace(text)));
        }
    }
}
