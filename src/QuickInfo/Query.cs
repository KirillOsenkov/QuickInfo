using System;

namespace QuickInfo
{
    public class Query
    {
        public string OriginalInput { get; }
        public string OriginalInputTrim { get; }
        public bool IsHelp { get; }
        public object Structure { get; }

        public Query(string input)
        {
            OriginalInput = input ?? "";
            OriginalInputTrim = OriginalInput.Trim();
            IsHelp = OriginalInputTrim == "?" || string.Equals(OriginalInputTrim, "help", StringComparison.OrdinalIgnoreCase);
            Structure = StructureParser.Parse(OriginalInput);
        }

        public T TryGetStructure<T>()
        {
            return StructureParser.TryGetStructure<T>(Structure);
        }
    }
}
