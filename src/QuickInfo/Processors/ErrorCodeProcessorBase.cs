using System;
using System.Collections.Generic;
using System.Globalization;

namespace QuickInfo
{
    public abstract class ErrorCodeProcessorBase : IProcessor
    {
        protected abstract Dictionary<int, (string, string)> Lookup { get; }

        protected abstract int HelpExampleLookupCode { get; }

        // the code of each name, for a query such as "E_FAIL"
        private Dictionary<string, int> codesByName;

        private Dictionary<string, int> CodesByName
        {
            get
            {
                if (codesByName == null)
                {
                    var result = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                    foreach (var kvp in Lookup)
                    {
                        // Several names can stand for one code: "E_NOT_SET / ERROR_NOT_FOUND".
                        foreach (var name in kvp.Value.Item1.Split(nameSeparators, StringSplitOptions.RemoveEmptyEntries))
                        {
                            if (!result.ContainsKey(name))
                            {
                                result.Add(name, kvp.Key);
                            }
                        }
                    }

                    codesByName = result;
                }

                return codesByName;
            }
        }

        private static readonly char[] nameSeparators = { ' ', '/' };

        public object GetResult(Query query)
        {
            if (query.IsHelp)
            {
                (string Name, string Description) = Lookup[this.HelpExampleLookupCode];
                return NodeFactory.HelpTable(
                    ($"0x{this.HelpExampleLookupCode.ToString("X")}", $"{Name} - {Description}"),
                    (Name, "Error code by its name"));
            }

            (string Name, string Description) resultInternal = this.LookUpInternal(query);

            if (resultInternal.Name is null && resultInternal.Description is null)
            {
                return LookUpByName(query.OriginalInputTrim);
            }

            return Encode(resultInternal);
        }

        private object LookUpByName(string input)
        {
            // A name has an underscore: "E_FAIL", "ERROR_ACCESS_DENIED", "STATUS_PENDING".
            if (input.Length < 4 || input.Length > 80 || input.IndexOf('_') == -1)
            {
                return null;
            }

            if (!CodesByName.TryGetValue(input, out int code))
            {
                return null;
            }

            var (name, description) = Lookup[code];
            var result = new List<object>(3);
            result.Add(NodeFactory.Label(name));
            result.Add(NodeFactory.FixedParagraph($"0x{code.ToString("X8", CultureInfo.InvariantCulture)} = {code.ToString(CultureInfo.InvariantCulture)}"));
            if (!string.IsNullOrEmpty(description))
            {
                result.Add(NodeFactory.FixedParagraph(description));
            }

            return result;
        }

        private (string Name, string Description) LookUpInternal(Query query)
        {
            var structure = query.TryGetStructure<Integer>();
            if (structure == null)
            {
                return (null, null);
            }

            if (structure.TryGetInt32(out int code) && Lookup.TryGetValue(code, out var result))
            {
                return result;
            }

            // Hex text that starts with a digit 8 to F, such as "0xB7", is read as the negative
            // two's complement value -73. Look up the unsigned value 183 as well.
            if (structure.Kind == IntegerKind.Hexadecimal &&
                structure.TryForceHexadecimalValue(out int unsignedCode) &&
                Lookup.TryGetValue(unsignedCode, out result))
            {
                return result;
            }

            return (null, null);
        }

        private static object Encode((string Name, string Description) result)
        {
            List<Object> encodedResult = new List<object>(2);
            encodedResult.Add(NodeFactory.Label(result.Name));
            if (!string.IsNullOrEmpty(result.Description))
            {
                encodedResult.Add(NodeFactory.FixedParagraph(result.Description));
            }

            return encodedResult;
        }
    }
}
