using System;

namespace QuickInfo
{
    public class Query
    {
        public string OriginalInput { get; }
        public string OriginalInputTrim { get; }

        /// <summary>
        /// True for "?" and "help", and for these followed by a text: "? color".
        /// </summary>
        public bool IsHelp { get; }

        /// <summary>
        /// The text after "?" or "help": only the help entries with this text are displayed.
        /// Null if the whole help is asked for.
        /// </summary>
        public string HelpFilter { get; }

        public object Structure { get; }

        public Query(string input)
        {
            OriginalInput = input ?? "";
            OriginalInputTrim = OriginalInput.Trim();

            IsHelp = OriginalInputTrim == "?" || string.Equals(OriginalInputTrim, "help", StringComparison.OrdinalIgnoreCase);
            if (!IsHelp)
            {
                string filter = null;
                if (OriginalInputTrim.StartsWith("? ", StringComparison.Ordinal))
                {
                    filter = OriginalInputTrim.Substring(2).Trim();
                }
                else if (OriginalInputTrim.StartsWith("help ", StringComparison.OrdinalIgnoreCase))
                {
                    filter = OriginalInputTrim.Substring(5).Trim();
                }

                if (!string.IsNullOrEmpty(filter))
                {
                    IsHelp = true;
                    HelpFilter = filter;
                }
            }

            Structure = StructureParser.Parse(OriginalInput);
        }

        public T TryGetStructure<T>()
        {
            return StructureParser.TryGetStructure<T>(Structure);
        }
    }
}
