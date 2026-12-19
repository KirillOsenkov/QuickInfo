using System;
using System.Collections.Generic;
using System.Linq;

namespace QuickInfo
{
    public class StructureParser
    {
        private List<IStructureParser> structureParsers = new List<IStructureParser>();

        public static StructureParser Instance { get; } = new StructureParser();

        public StructureParser()
        {
            Add(new UnitParser());
            Add(new Keyword("rgb"));
            Add(new Keyword("in"));
            Add(new Keyword("to"));
            Add(new Keyword("hex"));
            Add(new Invocation());
            Add(new Prefix("#"));
            Add(new Prefix("U+", "u+", "\\U", "\\u"));
            Add(new Prefix("utf8 ", "utf-8 ", "utf "));
            Add(new Prefix("unicode ", "char ", "emoji "));
            Add(new Integer());
            Add(new Double());
            Add(new InfixOperator("+"));
            Add(new SeparatedList(','));
            Add(new SeparatedList(' '));
            Add(new RandomInteger());
        }

        public void Add(IStructureParser structureParser)
        {
            structureParsers.Add(structureParser);
        }

        // A parser calls Parse again for parts of its input, and an input such as "mmmmmmmm"
        // can be split into parts in a number of ways that is exponential in its length.
        // The parts are the same strings again and again, so the result for each string
        // is stored for the duration of the outermost Parse call.
        [ThreadStatic]
        private static ParseState parseState;

        // The number of nested Parse calls is limited so that a long input cannot
        // use up the stack. "1 + 2 + 3" needs one level for each operator, and one level
        // is five stack frames. 64 levels fit in a thread stack of 256 KB.
        private const int MaxDepth = 64;

        private sealed class ParseState
        {
            public readonly Dictionary<string, object> Results = new Dictionary<string, object>(StringComparer.Ordinal);
            public int Depth;
            public bool HasRandomResult;
        }

        public static object Parse(string input)
        {
            if (parseState != null)
            {
                return Instance.ParseWorker(input, parseState);
            }

            parseState = new ParseState();
            try
            {
                return Instance.ParseWorker(input, parseState);
            }
            finally
            {
                parseState = null;
            }
        }

        /// <summary>
        /// Called by a parser whose result differs from call to call for the same input.
        /// Such a result, and every result that contains it, is not stored for reuse.
        /// </summary>
        internal static void MarkResultAsRandom()
        {
            if (parseState != null)
            {
                parseState.HasRandomResult = true;
            }
        }

        /// <summary>
        /// Returns true if the input was read as a <typeparamref name="T"/>, and false if
        /// <see cref="TryGetStructure{T}"/> has to convert another structure to it.
        /// "1e3" is read as a Double (and as the hex Integer 0x1E3), "1e" is read as an Integer only.
        /// </summary>
        public static bool IsReadAs<T>(object instance)
        {
            if (instance is T)
            {
                return true;
            }

            return instance is IEnumerable<object> alternatives && alternatives.OfType<T>().Any();
        }

        public static T TryGetStructure<T>(object instance)
        {
            if (instance == null)
            {
                return default(T);
            }

            if (instance is T)
            {
                return (T)instance;
            }

            if (typeof(T) == typeof(Tuple<Double, Unit>) && instance is Tuple<Integer, Unit> intUnit)
            {
                return (T)(object)Tuple.Create((double)intUnit.Item1.Value, intUnit.Item2);
            }

            if (typeof(T) == typeof(byte[]))
            {
                var separatedList = TryGetStructure<SeparatedList>(instance);
                if (separatedList != null)
                {
                    var byteList = separatedList.GetStructuresOfType<Integer>();
                    if (byteList.Count == separatedList.Count)
                    {
                        List<byte> result = new List<byte>();
                        foreach (var b in byteList)
                        {
                            if (!b.TryForceHexadecimalValue(out int value) || value < 0 || value > 255)
                            {
                                result = null;
                                break;
                            }

                            result.Add((byte)value);
                        }

                        if (result != null)
                        {
                            return (T)(object)result.ToArray();
                        }
                    }
                }
            }

            IEnumerable<object> list = instance as IEnumerable<object>;
            if (list != null)
            {
                // The list has the alternative readings of one input. "1e3" is read as the hex
                // integer 0x1E3 and as the double 1000: a reading of the requested type is
                // returned before a reading that has to be converted to it.
                foreach (var item in list)
                {
                    if (item is T exactMatch)
                    {
                        return exactMatch;
                    }
                }

                foreach (var item in list)
                {
                    var structure = TryGetStructure<T>(item);
                    if (structure != null)
                    {
                        return structure;
                    }
                }
            }

            var integer = instance as Integer;
            if (integer != null && typeof(T) == typeof(Double))
            {
                return (T)(object)new Double((double)integer.UnsignedValue);
            }

            return default(T);
        }

        private object ParseWorker(string input, ParseState state)
        {
            if (string.IsNullOrEmpty(input))
            {
                return null;
            }

            input = input.Trim();

            if (state.Results.TryGetValue(input, out var storedResult))
            {
                return storedResult;
            }

            if (state.Depth >= MaxDepth)
            {
                return null;
            }

            bool outerHasRandomResult = state.HasRandomResult;
            state.HasRandomResult = false;
            state.Depth++;

            object parsed;
            try
            {
                parsed = ParseCore(input);
            }
            finally
            {
                state.Depth--;
            }

            if (!state.HasRandomResult)
            {
                state.Results[input] = parsed;
            }

            state.HasRandomResult |= outerHasRandomResult;

            return parsed;
        }

        private object ParseCore(string input)
        {
            var list = new List<object>();

            foreach (var parser in structureParsers)
            {
                var result = parser.TryParse(input);
                if (result != null)
                {
                    if (result is Double d && list.Count == 1 && list[0] is Integer integer && ((double)integer.Value) == d.Value)
                    {
                        // skip the double if the int is the same
                    }
                    else
                    {
                        list.Add(result);
                    }
                }
            }

            if (list.Count == 0)
            {
                return null;
            }
            else if (list.Count == 1)
            {
                return list[0];
            }
            else
            {
                return list;
            }
        }
    }
}
