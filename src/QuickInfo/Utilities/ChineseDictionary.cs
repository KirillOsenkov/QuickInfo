using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace QuickInfo;

public enum ChineseEntryKind
{
    /// <summary>
    /// A meaning in current use.
    /// </summary>
    Main,

    /// <summary>
    /// A meaning that is a variant of another word, obsolete, or an imitation of a sound.
    /// </summary>
    Secondary,

    /// <summary>
    /// A surname or another proper name of a word that also is a common word.
    /// </summary>
    Name,

    /// <summary>
    /// Only refers to another word: "used in ...", "see ...", "variant of ...".
    /// </summary>
    Reference
}

public sealed class ChineseEntry
{
    public ChineseEntry(string pinyin, IReadOnlyList<string> definitions, ChineseEntryKind kind)
    {
        Pinyin = pinyin;
        Definitions = definitions;
        Kind = kind;
    }

    /// <summary>
    /// Pinyin with tone marks, such as "nǐ hǎo".
    /// </summary>
    public string Pinyin { get; }

    public IReadOnlyList<string> Definitions { get; }

    public ChineseEntryKind Kind { get; }
}

/// <summary>
/// Reads a dictionary in the CC-CEDICT format and finds the entries of a word in simplified characters.
/// A word can have several entries (行 is xíng "to walk; OK" and háng "row; profession").
/// They are returned with the most useful one first: by <see cref="ChineseEntryKind"/>,
/// and entries of the same kind in the order in which they are in the file.
/// </summary>
public class ChineseDictionary
{
    private sealed class Line
    {
        public string Pinyin;
        public string Definitions;
        public Line Next;
    }

    private sealed class Candidate
    {
        public string Pinyin;
        public string[] Definitions;
        public ChineseEntryKind Kind;
    }

    private static readonly char[] slash = { '/' };
    private static readonly ChineseEntry[] noEntries = new ChineseEntry[0];

    private const string VariantPrefix = @"(?:\w+ ){0,2}variant of ";
    private const string WordReference = @"(?:[^\s\[|]+\|)?(?<word>[^\s\[|,]+)(?:\[(?<pinyin>[^\]]*)\])?";

    // "variant of 個|个[ge4]", "old variant of 以[yi3]"
    private static readonly Regex pureVariant = new Regex("^" + VariantPrefix + WordReference + "$", RegexOptions.Compiled);

    // "variant of 出[chu1] (classifier for plays)", "(variant of 才[cai2]) just now"
    private static readonly Regex startsWithVariant = new Regex(@"^\(?" + VariantPrefix, RegexOptions.Compiled);

    private static readonly Regex reference = new Regex(@"^(?:used in|see also|see|abbr\. for|also written) ", RegexOptions.Compiled);
    private static readonly Regex followedReference = new Regex("^(?:" + VariantPrefix + "|see also |see )" + WordReference, RegexOptions.Compiled);
    private static readonly Regex selfReference = new Regex("^(?:" + VariantPrefix + "|also written )" + WordReference + "$", RegexOptions.Compiled);
    private static readonly Regex pronunciationNote = new Regex(@"^(?:Taiwan|also) pr\. ", RegexOptions.Compiled);
    private static readonly Regex obsolete = new Regex(@"\((?:archaic|old|classical)\)", RegexOptions.Compiled);

    // "個|个": the traditional form, a bar and the simplified form
    private static readonly Regex traditionalAndSimplified = new Regex(@"[^\s\[\]|/(),，;:""]+\|([^\s\[\]|/(),，;:""]+)", RegexOptions.Compiled);

    private static readonly Regex pinyinInBrackets = new Regex(@"\[([^\]]+)\]", RegexOptions.Compiled);
    private static readonly Regex syllable = new Regex(@"([A-Za-zÜü:]+?)([1-5])", RegexOptions.Compiled);

    private readonly Dictionary<string, Line> lines = new Dictionary<string, Line>(StringComparer.Ordinal);

    public static ChineseDictionary Load(string filePath)
    {
        using var reader = new StreamReader(filePath, Encoding.UTF8);
        return Read(reader);
    }

    public static ChineseDictionary Read(TextReader reader)
    {
        var dictionary = new ChineseDictionary();

        string text;
        while ((text = reader.ReadLine()) != null)
        {
            dictionary.AddLine(text);
        }

        return dictionary;
    }

    public int Count => lines.Count;

    // 傳統 传统 [chuan2 tong3] /tradition/traditional/convention/
    private void AddLine(string text)
    {
        if (text.Length == 0 || text[0] == '#')
        {
            return;
        }

        int space1 = text.IndexOf(' ');
        int space2 = space1 < 0 ? -1 : text.IndexOf(' ', space1 + 1);
        int open = space2 < 0 ? -1 : text.IndexOf('[', space2);
        int close = open < 0 ? -1 : text.IndexOf(']', open);
        int firstSlash = close < 0 ? -1 : text.IndexOf('/', close);
        if (firstSlash < 0)
        {
            return;
        }

        // The traditional form, which is the first word of the line, is not used.
        var simplified = text.Substring(space1 + 1, space2 - space1 - 1);
        var line = new Line
        {
            Pinyin = text.Substring(open + 1, close - open - 1),
            Definitions = text.Substring(firstSlash)
        };

        if (lines.TryGetValue(simplified, out var existing))
        {
            while (existing.Next != null)
            {
                existing = existing.Next;
            }

            existing.Next = line;
        }
        else
        {
            lines.Add(simplified, line);
        }
    }

    public bool Contains(string word)
    {
        return lines.ContainsKey(word);
    }

    // The words by their pinyin without tones and spaces ("nihao"), and by each of their
    // definitions in lower case ("hello"). Both are filled by the first query that needs them.
    private Dictionary<string, List<string>> wordsByPinyin;
    private Dictionary<string, List<KeyValuePair<string, int>>> wordsByDefinition;
    private readonly object indexLock = new object();

    private static readonly char[] semicolon = { ';' };
    private const int MeaningWithNote = 100;

    private static readonly Regex parentheses = new Regex(@"\s*\([^)]*\)\s*", RegexOptions.Compiled);
    private static readonly Regex notDefinition = new Regex(
        @"^(?:CL:|surname |variant of |old variant of |see |see also |used in |abbr\. for |also written |also pr\. |Taiwan pr\. )", RegexOptions.Compiled);

    private void EnsureIndexes()
    {
        if (wordsByDefinition != null)
        {
            return;
        }

        lock (indexLock)
        {
            if (wordsByDefinition != null)
            {
                return;
            }

            var byPinyin = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            var byDefinition = new Dictionary<string, List<KeyValuePair<string, int>>>(StringComparer.Ordinal);

            foreach (var kvp in lines)
            {
                for (var line = kvp.Value; line != null; line = line.Next)
                {
                    var key = GetPinyinKey(line.Pinyin);
                    if (key.Length > 0)
                    {
                        if (!byPinyin.TryGetValue(key, out var words))
                        {
                            byPinyin.Add(key, words = new List<string>(1));
                        }

                        if (words.Count == 0 || words[words.Count - 1] != kvp.Key)
                        {
                            words.Add(kvp.Key);
                        }
                    }

                    var definitions = line.Definitions.Split(slash, StringSplitOptions.RemoveEmptyEntries);
                    // The place of a meaning: the earlier in the line, the more it is the main meaning
                    // of the word. A definition has one meaning or several of them: "to eat; to consume".
                    int place = 0;
                    foreach (var definition in definitions)
                    {
                        foreach (var meaning in definition.Split(semicolon))
                        {
                            var meaningKey = GetDefinitionKey(meaning);
                            if (meaningKey == null)
                            {
                                continue;
                            }

                            if (!byDefinition.TryGetValue(meaningKey, out var entries))
                            {
                                byDefinition.Add(meaningKey, entries = new List<KeyValuePair<string, int>>(1));
                            }

                            // A meaning with a note in parentheses, such as "hello (when answering the phone)"
                            // or "(literary) to eat", is after the meanings without a note.
                            int rank = place + (meaning.IndexOf('(') >= 0 ? MeaningWithNote : 0);
                            entries.Add(new KeyValuePair<string, int>(kvp.Key, rank));
                            place++;
                        }
                    }
                }
            }

            wordsByPinyin = byPinyin;

            // assigned last: the other field is read after this one is not null
            wordsByDefinition = byDefinition;
        }
    }

    /// <summary>
    /// The letters of pinyin in lower case, without tones and spaces: "nihao" for "ni3 hao3",
    /// "nǐ hǎo" and "Ni Hao". The letter ü is "v", as it is typed on a keyboard: "lv" for "lu:4" and "lǜ".
    /// </summary>
    public static string GetPinyinKey(string pinyin)
    {
        var sb = new StringBuilder(pinyin.Length);
        foreach (char original in pinyin.Normalize(NormalizationForm.FormD))
        {
            char c = char.ToLowerInvariant(original);
            if (c >= 'a' && c <= 'z')
            {
                sb.Append(c);
            }
            else if (c == ':' || c == '\u0308')
            {
                // "u:" and "u" with a combining diaeresis are ü
                if (sb.Length > 0 && sb[sb.Length - 1] == 'u')
                {
                    sb[sb.Length - 1] = 'v';
                }
            }
        }

        return sb.ToString();
    }

    /// <summary>
    /// A definition as it is compared with a query: in lower case, without the parts in
    /// parentheses and without "to" before a verb. Returns null for a note that is not a meaning.
    /// </summary>
    public static string GetDefinitionKey(string definition)
    {
        if (notDefinition.IsMatch(definition))
        {
            return null;
        }

        if (definition.IndexOf('(') >= 0)
        {
            definition = parentheses.Replace(definition, " ");
        }

        definition = definition.Trim().ToLowerInvariant();
        if (definition.StartsWith("to ", StringComparison.Ordinal))
        {
            definition = definition.Substring(3);
        }

        if (definition.StartsWith("a ", StringComparison.Ordinal) || definition.StartsWith("the ", StringComparison.Ordinal))
        {
            definition = definition.Substring(definition.IndexOf(' ') + 1);
        }

        return definition.Length == 0 || definition.Length > 40 ? null : definition;
    }

    /// <summary>
    /// Returns the words that have the given pinyin. Pinyin without tones ("ni hao", "nihao")
    /// finds every word with these letters. Pinyin with tone numbers ("ni3 hao3") or tone marks
    /// ("nǐ hǎo") finds only the words with these tones.
    /// </summary>
    public IReadOnlyList<string> FindByPinyin(string pinyin)
    {
        var key = GetPinyinKey(pinyin);
        if (key.Length == 0)
        {
            return new string[0];
        }

        EnsureIndexes();
        if (!wordsByPinyin.TryGetValue(key, out var words))
        {
            return new string[0];
        }

        // the query with tones, in the two ways to write them
        string numbered = GetNumberedPinyin(pinyin);
        bool hasNumbers = numbered.Any(c => c >= '1' && c <= '4');
        string marked = RemoveSeparators(pinyin).ToLowerInvariant();
        bool hasMarks = !hasNumbers && marked.Any(c => c > 0x7F && c != 'ü');
        if (!hasNumbers && !hasMarks)
        {
            return words;
        }

        var result = new List<string>();
        foreach (var word in words)
        {
            for (var line = lines[word]; line != null; line = line.Next)
            {
                bool isMatch = hasNumbers
                    ? GetNumberedPinyin(line.Pinyin) == numbered
                    : RemoveSeparators(ToToneMarks(line.Pinyin)).ToLowerInvariant() == marked;
                if (isMatch)
                {
                    result.Add(word);
                    break;
                }
            }
        }

        return result;
    }

    // "ni3hao3" for "Ni3 hao3"; the neutral tone, which is written as 5 or as nothing, is left out
    private static string GetNumberedPinyin(string pinyin)
    {
        var sb = new StringBuilder(pinyin.Length);
        foreach (char original in pinyin.Replace("u:", "v").Replace("U:", "v").Replace("ü", "v").Replace("Ü", "v"))
        {
            char c = char.ToLowerInvariant(original);
            if ((c >= 'a' && c <= 'z') || (c >= '1' && c <= '4'))
            {
                sb.Append(c);
            }
        }

        return sb.ToString();
    }

    private static string RemoveSeparators(string pinyin)
    {
        return pinyin.Replace(" ", "").Replace("'", "").Replace("-", "").Normalize(NormalizationForm.FormC);
    }

    /// <summary>
    /// Returns true if an entry of the word has the given pinyin, with or without tones.
    /// </summary>
    public static bool HasPinyin(ChineseEntry entry, string pinyin)
    {
        return GetPinyinKey(entry.Pinyin) == GetPinyinKey(pinyin);
    }

    /// <summary>
    /// Returns the words that have the given English word or phrase as one of their definitions,
    /// and for each the place of that definition among the definitions of its line: the first
    /// definition of a word is its main meaning.
    /// </summary>
    public IReadOnlyList<KeyValuePair<string, int>> FindByDefinition(string english)
    {
        var key = GetDefinitionKey(english);
        if (key == null)
        {
            return new KeyValuePair<string, int>[0];
        }

        EnsureIndexes();
        if (wordsByDefinition.TryGetValue(key, out var words))
        {
            return words;
        }

        return new KeyValuePair<string, int>[0];
    }

    /// <summary>
    /// Returns the entries of the word, the most useful one first, or an empty list.
    /// </summary>
    public IReadOnlyList<ChineseEntry> Lookup(string word)
    {
        return Lookup(word, followReference: true);
    }

    private IReadOnlyList<ChineseEntry> Lookup(string word, bool followReference)
    {
        if (word == null || !lines.TryGetValue(word, out var line))
        {
            return noEntries;
        }

        var candidates = new List<Candidate>();
        var seen = new HashSet<string>();
        for (; line != null; line = line.Next)
        {
            // Two traditional words with the same simplified form can have the same entry (那裏 and 那裡).
            if (!seen.Add(line.Pinyin + line.Definitions))
            {
                continue;
            }

            var definitions = line.Definitions.Split(slash, StringSplitOptions.RemoveEmptyEntries);
            if (definitions.Length > 0)
            {
                candidates.Add(new Candidate { Pinyin = line.Pinyin, Definitions = definitions });
            }
        }

        if (candidates.Count == 0)
        {
            return noEntries;
        }

        // An entry of a traditional variant only says "variant of" the word that was looked up.
        var withoutSelfVariants = candidates.Where(c => !IsVariantOf(c, word)).ToList();
        if (withoutSelfVariants.Count > 0)
        {
            candidates = withoutSelfVariants;
        }

        bool hasCommonWord = candidates.Any(c => !IsCapitalized(c.Pinyin));
        foreach (var candidate in candidates)
        {
            candidate.Kind = GetKind(candidate, hasCommonWord);
        }

        // OrderBy keeps the order of the file for entries of the same kind.
        candidates = candidates.OrderBy(c => c.Kind).ToList();

        var result = candidates
            .Select(c => new ChineseEntry(ToToneMarks(c.Pinyin), Clean(c.Definitions, word), c.Kind))
            .ToList();

        if (followReference && result[0].Kind == ChineseEntryKind.Reference)
        {
            // Every entry only refers to another word: the definitions of that word are added.
            var referenced = FindReferencedEntry(candidates[0].Definitions[0], word);
            if (referenced != null)
            {
                result[0] = new ChineseEntry(
                    result[0].Pinyin,
                    result[0].Definitions.Concat(referenced.Definitions).ToArray(),
                    ChineseEntryKind.Reference);
            }
        }

        return result;
    }

    private ChineseEntry FindReferencedEntry(string definition, string word)
    {
        var match = followedReference.Match(definition);
        if (!match.Success)
        {
            return null;
        }

        var referencedWord = match.Groups["word"].Value;
        if (referencedWord == word)
        {
            return null;
        }

        var entries = Lookup(referencedWord, followReference: false);
        if (entries.Count == 0)
        {
            return null;
        }

        var pinyin = NormalizePinyin(ToToneMarks(match.Groups["pinyin"].Value));
        return entries.FirstOrDefault(e => NormalizePinyin(e.Pinyin) == pinyin) ?? entries[0];
    }

    private static string NormalizePinyin(string pinyin)
    {
        return pinyin.Replace(" ", "").ToLowerInvariant();
    }

    private static bool IsCapitalized(string pinyin)
    {
        return pinyin.Length > 0 && char.IsUpper(pinyin[0]);
    }

    private static bool IsVariantOf(Candidate candidate, string word)
    {
        bool any = false;
        foreach (var definition in candidate.Definitions)
        {
            if (pronunciationNote.IsMatch(definition))
            {
                continue;
            }

            var match = pureVariant.Match(definition);
            if (!match.Success || match.Groups["word"].Value != word)
            {
                return false;
            }

            any = true;
        }

        return any;
    }

    private static ChineseEntryKind GetKind(Candidate candidate, bool hasCommonWord)
    {
        var definitions = candidate.Definitions.Where(d => !pronunciationNote.IsMatch(d)).ToList();
        if (definitions.Count == 0)
        {
            return ChineseEntryKind.Reference;
        }

        if (definitions.All(d => d.StartsWith("surname ", StringComparison.Ordinal)))
        {
            return ChineseEntryKind.Name;
        }

        if (definitions.All(d => pureVariant.IsMatch(d) || reference.IsMatch(d)))
        {
            return ChineseEntryKind.Reference;
        }

        if (hasCommonWord && IsCapitalized(candidate.Pinyin))
        {
            return ChineseEntryKind.Name;
        }

        if (startsWithVariant.IsMatch(definitions[0]) ||
            definitions[0].StartsWith("(onom.)", StringComparison.Ordinal) ||
            definitions.Where(d => !pureVariant.IsMatch(d)).All(d => obsolete.IsMatch(d)))
        {
            return ChineseEntryKind.Secondary;
        }

        return ChineseEntryKind.Main;
    }

    private static string[] Clean(string[] definitions, string word)
    {
        // "variant of 只[zhi3]" and "also written 里[li3]" say nothing in the entry of that same word.
        var kept = definitions.Where(d =>
        {
            var match = selfReference.Match(d);
            return !match.Success || match.Groups["word"].Value != word;
        }).ToArray();

        if (kept.Length == 0)
        {
            kept = (string[])definitions.Clone();
        }

        for (int i = 0; i < kept.Length; i++)
        {
            kept[i] = CleanText(kept[i]);
        }

        return kept;
    }

    /// <summary>
    /// Removes the traditional form from references to other words ("個|个[ge4]" becomes "个[gè]")
    /// and writes the pinyin in brackets with tone marks.
    /// </summary>
    public static string CleanText(string definition)
    {
        if (definition.IndexOf('|') >= 0)
        {
            definition = traditionalAndSimplified.Replace(definition, "$1");
        }

        if (definition.IndexOf('[') >= 0)
        {
            definition = pinyinInBrackets.Replace(definition, m => "[" + ToToneMarks(m.Groups[1].Value) + "]");
        }

        return definition;
    }

    /// <summary>
    /// Converts pinyin with tone numbers to pinyin with tone marks: "ni3 hao3" to "nǐ hǎo", "lu:4" to "lǜ".
    /// Text that is not a syllable with a tone number is returned as it is.
    /// </summary>
    public static string ToToneMarks(string pinyin)
    {
        if (string.IsNullOrEmpty(pinyin))
        {
            return pinyin;
        }

        return syllable.Replace(pinyin, m => AddToneMark(m.Groups[1].Value, m.Groups[2].Value[0] - '0') ?? m.Value);
    }

    private const string Vowels = "aeiouüAEIOUÜ";

    private static readonly string[] marked =
    {
        "āáǎà", "ēéěè", "īíǐì", "ōóǒò", "ūúǔù", "ǖǘǚǜ",
        "ĀÁǍÀ", "ĒÉĚÈ", "ĪÍǏÌ", "ŌÓǑÒ", "ŪÚǓÙ", "ǕǗǙǛ"
    };

    // combining macron, acute accent, caron and grave accent, for the syllables without a vowel: m, n, ng
    private static readonly char[] combiningMarks = { '\u0304', '\u0301', '\u030C', '\u0300' };

    private static string AddToneMark(string letters, int tone)
    {
        letters = letters.Replace("u:", "ü").Replace("U:", "Ü");
        if (letters.IndexOf(':') >= 0)
        {
            return null;
        }

        if (tone == 5)
        {
            // the neutral tone has no mark
            return letters;
        }

        int index = letters.IndexOfAny(new[] { 'a', 'e', 'A', 'E' });
        if (index < 0)
        {
            index = letters.IndexOf("ou", StringComparison.OrdinalIgnoreCase);
        }

        if (index < 0)
        {
            index = letters.LastIndexOfAny(Vowels.ToCharArray());
        }

        if (index >= 0)
        {
            var replacement = marked[Vowels.IndexOf(letters[index])][tone - 1];
            return letters.Substring(0, index) + replacement + letters.Substring(index + 1);
        }

        // the interjections "m2", "n2", "ng4", "hng"
        index = letters.IndexOfAny(new[] { 'n', 'm', 'N', 'M' });
        if (index >= 0)
        {
            return letters.Insert(index + 1, combiningMarks[tone - 1].ToString()).Normalize(NormalizationForm.FormC);
        }

        return null;
    }
}
