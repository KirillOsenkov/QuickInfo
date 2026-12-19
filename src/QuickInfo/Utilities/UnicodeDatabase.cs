using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace QuickInfo
{
    /// <summary>
    /// Character names, general categories and blocks from the Unicode Character Database (UCD).
    /// </summary>
    /// <remarks>
    /// The data is read from three UCD files that are embedded in this assembly:
    /// Blocks.txt, extracted/DerivedGeneralCategory.txt and extracted/DerivedName.txt.
    /// To update to a new Unicode version, replace the three files in Resources\Unicode with the
    /// files from https://www.unicode.org/Public/{version}/ucd/. No code change is needed
    /// as long as the format of the files is the same.
    /// </remarks>
    public static class UnicodeDatabase
    {
        /// <summary>The highest Unicode code point, U+10FFFF.</summary>
        public const int MaxCodePoint = 0x10FFFF;

        /// <summary>The value of the Block property for a code point that is in no block.</summary>
        public const string NoBlock = "No_Block";

        private const string ResourcePrefix = "QuickInfo.Unicode.";

        // The General_Category abbreviations of UAX #44, at the index of the matching UnicodeCategory value.
        private static readonly string[] categoryShortNames =
        {
            "Lu", "Ll", "Lt", "Lm", "Lo",
            "Mn", "Mc", "Me",
            "Nd", "Nl", "No",
            "Zs", "Zl", "Zp",
            "Cc", "Cf", "Cs", "Co",
            "Pc", "Pd", "Ps", "Pe", "Pi", "Pf", "Po",
            "Sm", "Sc", "Sk", "So",
            "Cn"
        };

        private static readonly Lazy<Data> data = new Lazy<Data>(Load);

        /// <summary>The version of the Unicode Standard of the embedded data files.</summary>
        public static Version Version => data.Value.Version;

        /// <summary>All blocks, ordered by code point.</summary>
        public static IReadOnlyList<UnicodeBlock> Blocks => data.Value.Blocks;

        /// <summary>
        /// Returns the Name property of a code point, or null if the code point has no name.
        /// Unassigned, private use, surrogate and control code points have no name.
        /// </summary>
        public static string GetName(int codePoint)
        {
            var data = UnicodeDatabase.data.Value;

            if (data.Names.TryGetValue(codePoint, out var name))
            {
                return name;
            }

            if (TryFind(data.NamePatterns, codePoint, out var pattern))
            {
                // "CJK UNIFIED IDEOGRAPH-*" is the pattern for the name "CJK UNIFIED IDEOGRAPH-4E00".
                return pattern.Replace("*", codePoint.ToString("X4", CultureInfo.InvariantCulture));
            }

            return null;
        }

        /// <summary>
        /// Returns the General_Category property of a code point.
        /// The category of an unassigned code point is <see cref="UnicodeCategory.OtherNotAssigned"/>.
        /// </summary>
        public static UnicodeCategory GetCategory(int codePoint)
        {
            if (TryFind(data.Value.Categories, codePoint, out var category))
            {
                return category;
            }

            return UnicodeCategory.OtherNotAssigned;
        }

        /// <summary>
        /// Returns the block that contains a code point.
        /// If the code point is in no block, the <see cref="UnicodeBlock.Name"/> of the result is null.
        /// </summary>
        public static UnicodeBlock GetBlock(int codePoint)
        {
            TryFind(data.Value.BlockRanges, codePoint, out var block);
            return block;
        }

        /// <summary>
        /// Returns the two-letter abbreviation of a general category, for example "Lu" for
        /// <see cref="UnicodeCategory.UppercaseLetter"/>.
        /// </summary>
        public static string GetShortName(this UnicodeCategory category)
        {
            int index = (int)category;
            if (index < 0 || index >= categoryShortNames.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(category));
            }

            return categoryShortNames[index];
        }

        private static Data Load()
        {
            Version version = null;

            var blocks = ReadFile("Blocks.txt", ref version)
                .Select(r => new Range<UnicodeBlock>(r.First, r.Last, new UnicodeBlock(r.Value, r.First, r.Last)))
                .ToArray();

            var categories = ReadFile("DerivedGeneralCategory.txt", ref version)
                .Select(r => new Range<UnicodeCategory>(r.First, r.Last, ParseCategory(r.Value)))
                .ToArray();

            var names = new Dictionary<int, string>();
            var namePatterns = new List<Range<string>>();
            foreach (var range in ReadFile("DerivedName.txt", ref version))
            {
                if (range.First == range.Last && range.Value.IndexOf('*') < 0)
                {
                    names[range.First] = range.Value;
                }
                else
                {
                    namePatterns.Add(range);
                }
            }

            return new Data
            {
                Version = version,
                BlockRanges = Sort(blocks, "Blocks.txt"),
                Blocks = blocks.Select(b => b.Value).ToArray(),
                Categories = Sort(categories, "DerivedGeneralCategory.txt"),
                Names = names,
                NamePatterns = Sort(namePatterns.ToArray(), "DerivedName.txt")
            };
        }

        /// <summary>
        /// Reads the lines of the form "0041..005A ; value # comment" or "0041 ; value" from a UCD file.
        /// </summary>
        private static List<Range<string>> ReadFile(string fileName, ref Version version)
        {
            var result = new List<Range<string>>();

            var assembly = typeof(UnicodeDatabase).Assembly;
            var stream = assembly.GetManifestResourceStream(ResourcePrefix + fileName);
            if (stream == null)
            {
                throw new InvalidOperationException($"The resource {ResourcePrefix + fileName} was not found in {assembly.GetName().Name}.");
            }

            using (var reader = new StreamReader(stream))
            {
                // The first line is "# Blocks-18.0.0.txt".
                var firstLine = reader.ReadLine() ?? "";
                var match = Regex.Match(firstLine, @"-(\d+\.\d+\.\d+)\.txt");
                if (!match.Success)
                {
                    throw new InvalidDataException($"The first line of {fileName} does not contain the Unicode version: {firstLine}");
                }

                var fileVersion = new Version(match.Groups[1].Value);
                if (version == null)
                {
                    version = fileVersion;
                }
                else if (version != fileVersion)
                {
                    throw new InvalidDataException($"{fileName} is from Unicode {fileVersion}, and another data file is from Unicode {version}.");
                }

                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    int comment = line.IndexOf('#');
                    if (comment >= 0)
                    {
                        line = line.Substring(0, comment);
                    }

                    int separator = line.IndexOf(';');
                    if (separator < 0)
                    {
                        continue;
                    }

                    var codePoints = line.Substring(0, separator).Trim();
                    var value = line.Substring(separator + 1).Trim();

                    int dots = codePoints.IndexOf("..", StringComparison.Ordinal);
                    int first = ParseCodePoint(dots < 0 ? codePoints : codePoints.Substring(0, dots), fileName);
                    int last = dots < 0 ? first : ParseCodePoint(codePoints.Substring(dots + 2), fileName);
                    if (last < first)
                    {
                        throw new InvalidDataException($"Invalid code point range in {fileName}: {codePoints}");
                    }

                    result.Add(new Range<string>(first, last, value));
                }
            }

            return result;
        }

        private static int ParseCodePoint(string text, string fileName)
        {
            if (!int.TryParse(text, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out int codePoint) ||
                codePoint < 0 ||
                codePoint > MaxCodePoint)
            {
                throw new InvalidDataException($"Invalid code point in {fileName}: {text}");
            }

            return codePoint;
        }

        private static UnicodeCategory ParseCategory(string shortName)
        {
            int index = Array.IndexOf(categoryShortNames, shortName);
            if (index < 0)
            {
                throw new InvalidDataException($"Unknown general category in DerivedGeneralCategory.txt: {shortName}");
            }

            return (UnicodeCategory)index;
        }

        /// <summary>
        /// Sorts the ranges by code point, which <see cref="TryFind"/> requires, and checks that no two ranges overlap.
        /// </summary>
        private static Range<T>[] Sort<T>(Range<T>[] ranges, string fileName)
        {
            Array.Sort(ranges, (left, right) => left.First.CompareTo(right.First));

            for (int i = 1; i < ranges.Length; i++)
            {
                if (ranges[i].First <= ranges[i - 1].Last)
                {
                    throw new InvalidDataException($"{fileName} has two entries for U+{ranges[i].First:X4}.");
                }
            }

            return ranges;
        }

        private static bool TryFind<T>(Range<T>[] sortedRanges, int codePoint, out T value)
        {
            int low = 0;
            int high = sortedRanges.Length - 1;

            while (low <= high)
            {
                int middle = low + (high - low) / 2;
                if (codePoint < sortedRanges[middle].First)
                {
                    high = middle - 1;
                }
                else if (codePoint > sortedRanges[middle].Last)
                {
                    low = middle + 1;
                }
                else
                {
                    value = sortedRanges[middle].Value;
                    return true;
                }
            }

            value = default;
            return false;
        }

        private sealed class Data
        {
            public Version Version;
            public UnicodeBlock[] Blocks;
            public Range<UnicodeBlock>[] BlockRanges;
            public Range<UnicodeCategory>[] Categories;

            // The names that are listed for a single code point.
            public Dictionary<int, string> Names;

            // The names that are listed as a pattern for a range, such as "CJK UNIFIED IDEOGRAPH-*".
            public Range<string>[] NamePatterns;
        }

        private readonly struct Range<T>
        {
            public readonly int First;
            public readonly int Last;
            public readonly T Value;

            public Range(int first, int last, T value)
            {
                First = first;
                Last = last;
                Value = value;
            }
        }
    }

    /// <summary>
    /// A block of the Unicode Standard: a named, contiguous range of code points.
    /// </summary>
    public readonly struct UnicodeBlock
    {
        public UnicodeBlock(string name, int firstCodePoint, int lastCodePoint)
        {
            Name = name;
            FirstCodePoint = firstCodePoint;
            LastCodePoint = lastCodePoint;
        }

        /// <summary>The name of the block, for example "Basic Latin". Null for the default value.</summary>
        public string Name { get; }

        public int FirstCodePoint { get; }

        public int LastCodePoint { get; }

        /// <summary>All code points of the block, assigned or not, in ascending order.</summary>
        public IEnumerable<int> CodePoints => Enumerable.Range(FirstCodePoint, LastCodePoint - FirstCodePoint + 1);

        public bool Contains(int codePoint) => codePoint >= FirstCodePoint && codePoint <= LastCodePoint;

        public override string ToString() => $"{FirstCodePoint:X4}..{LastCodePoint:X4}; {Name}";
    }
}
