using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using static QuickInfo.NodeFactory;

namespace QuickInfo
{
    [Processor("New GUID", Order = 10)]
    public class RandomGuid : IProcessor
    {
        private HashSet<string> triggerStrings = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "guid",
            "new guid",
            "guid()",
            "new guid()"
        };

        // guid 5, 5 guids
        private static readonly Regex several = new Regex(
            @"^(?:(?:new )?guids? (\d{1,3})|(\d{1,3}) (?:new )?guids?)$",
            RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private const int MaxCount = 100;

        public object GetResult(Query query)
        {
            if (query.IsHelp)
            {
                return HelpTable(
                    ("guid", "Random Guid"),
                    ("guid 5", "Several random Guids"));
            }

            if (triggerStrings.Contains(query.OriginalInputTrim))
            {
                var guid = Guid.NewGuid();
                return new[]
                {
                    FixedParagraph(guid.ToString("D")),
                    FixedParagraph(guid.ToString("D").ToUpperInvariant())
                };
            }

            var match = several.Match(query.OriginalInputTrim);
            if (match.Success)
            {
                var number = match.Groups[1].Success ? match.Groups[1].Value : match.Groups[2].Value;
                int count = int.Parse(number, CultureInfo.InvariantCulture);
                if (count >= 1 && count <= MaxCount)
                {
                    return Enumerable.Range(0, count).Select(i => (object)FixedParagraph(Guid.NewGuid().ToString("D"))).ToArray();
                }
            }

            return null;
        }
    }
}
