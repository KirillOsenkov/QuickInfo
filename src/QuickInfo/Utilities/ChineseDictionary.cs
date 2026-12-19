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
/// One word of pinyin that was split into words: the words of the dictionary that have this pinyin.
/// </summary>
public sealed class ChinesePinyinPart
{
    private readonly Func<string, bool> isPinyin;

    internal ChinesePinyinPart(IReadOnlyList<string> words, Func<string, bool> isPinyin)
    {
        Words = words;
        this.isPinyin = isPinyin;
    }

    /// <summary>
    /// The words with this pinyin, the most likely one first.
    /// </summary>
    public IReadOnlyList<string> Words { get; }

    /// <summary>
    /// Returns true if the entry has the pinyin of this part, with the tones that were given.
    /// </summary>
    public bool IsPinyinOf(ChineseEntry entry)
    {
        return isPinyin(entry.Pinyin);
    }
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
    private HashSet<string> syllables;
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
            var singleSyllables = new HashSet<string>(StringComparer.Ordinal);
            var byDefinition = new Dictionary<string, List<KeyValuePair<string, int>>>(StringComparer.Ordinal);

            foreach (var kvp in lines)
            {
                for (var line = kvp.Value; line != null; line = line.Next)
                {
                    var key = GetPinyinKey(line.Pinyin);
                    if (key.Length > 0)
                    {
                        // the pinyin of a word of one character, such as "hao3", is one syllable
                        if (kvp.Key.Length == 1 && line.Pinyin.IndexOf(' ') < 0)
                        {
                            singleSyllables.Add(key);
                        }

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
            syllables = singleSyllables;

            // assigned last: the other fields are read after this one is not null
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
    /// Returns true if the text is the pinyin of one syllable, with or without a tone: "hao", "hao3", "hǎo".
    /// </summary>
    public bool IsSyllable(string text)
    {
        EnsureIndexes();
        return syllables.Contains(GetPinyinKey(text));
    }

    /// <summary>
    /// Pinyin as it is compared: the letters as in <see cref="GetPinyinKey"/>, and where a tone
    /// or the end of a syllable is written.
    /// </summary>
    private sealed class ParsedPinyin
    {
        public string Letters;

        // For each letter: the tone 1 to 5 that is written at this letter, as a mark on the letter
        // or as a number after it, or 0.
        public int[] Tones;

        // For each letter: true if a space, an apostrophe or a tone number is written before it,
        // which is the end of a syllable.
        public bool[] Breaks;

        /// <summary>
        /// For each letter the tone of its syllable. A syllable without a tone has the neutral tone, 5.
        /// Used for the pinyin of the dictionary, where the end of every syllable is written.
        /// </summary>
        public int[] GetTonesOfSyllables()
        {
            var result = new int[Letters.Length];
            int start = 0;
            for (int i = 1; i <= Letters.Length; i++)
            {
                if (i < Letters.Length && !Breaks[i])
                {
                    continue;
                }

                int tone = 5;
                for (int k = start; k < i; k++)
                {
                    if (Tones[k] != 0)
                    {
                        tone = Tones[k];
                    }
                }

                for (int k = start; k < i; k++)
                {
                    result[k] = tone;
                }

                start = i;
            }

            return result;
        }

        public bool IsOneSyllable
        {
            get
            {
                for (int i = 1; i < Letters.Length; i++)
                {
                    if (Breaks[i])
                    {
                        return false;
                    }
                }

                return true;
            }
        }
    }

    // macron, acute accent, caron and grave accent: the marks of the tones 1 to 4
    private const string ToneMarks = "\u0304\u0301\u030C\u0300";

    private static ParsedPinyin ParsePinyin(string pinyin)
    {
        var letters = new StringBuilder(pinyin.Length);
        var tones = new List<int>(pinyin.Length);
        var breaks = new List<bool>(pinyin.Length);
        bool isBreak = false;

        foreach (char original in pinyin.Normalize(NormalizationForm.FormD))
        {
            char c = char.ToLowerInvariant(original);
            if (c >= 'a' && c <= 'z')
            {
                letters.Append(c);
                tones.Add(0);
                breaks.Add(isBreak);
                isBreak = false;
            }
            else if (c == ':' || c == '\u0308')
            {
                // "u:" and "u" with a combining diaeresis are ü
                if (letters.Length > 0 && letters[letters.Length - 1] == 'u')
                {
                    letters[letters.Length - 1] = 'v';
                }
            }
            else if (ToneMarks.IndexOf(c) >= 0)
            {
                if (letters.Length > 0)
                {
                    tones[letters.Length - 1] = ToneMarks.IndexOf(c) + 1;
                }
            }
            else if (c >= '1' && c <= '5')
            {
                if (letters.Length > 0)
                {
                    tones[letters.Length - 1] = c - '0';
                }

                isBreak = true;
            }
            else
            {
                isBreak = true;
            }
        }

        return new ParsedPinyin
        {
            Letters = letters.ToString(),
            Tones = tones.ToArray(),
            Breaks = breaks.ToArray()
        };
    }

    /// <summary>
    /// Returns true if the pinyin of a word can be the part of the query that starts at the given letter
    /// and has the letters of the word: every tone of the query is the tone of that syllable of the word,
    /// and every end of a syllable in the query is the end of a syllable of the word.
    /// </summary>
    private static bool IsMatch(ParsedPinyin query, int start, ParsedPinyin word, int[] tonesOfWord)
    {
        for (int k = 0; k < word.Letters.Length; k++)
        {
            int tone = query.Tones[start + k];
            if (tone != 0 && tone != tonesOfWord[k])
            {
                return false;
            }

            if (k > 0 && query.Breaks[start + k] && !word.Breaks[k])
            {
                return false;
            }
        }

        return true;
    }

    // The words that have the pinyin of one part of a query, the most likely one first.
    private sealed class PinyinWords
    {
        public List<string> Words;

        // the frequency of the first word, as it is counted for this part of the query
        public double Frequency;
    }

    private sealed class PinyinPath
    {
        public double Score;
        public int End;
        public int RankAtEnd;
    }

    // the most letters in the pinyin of one word
    private const int MaxLettersOfWord = 40;

    // the number of ways to split the rest of the pinyin that are kept for each letter
    private const int PathsPerLetter = 8;

    /// <summary>
    /// Splits pinyin of several words, with or without spaces and tones ("ni hao ma", "nihaoma",
    /// "ni3 hao3 ma5"), into words of the dictionary. Pinyin without tones can be split and read
    /// in several ways: the readings are returned with the most likely one first. The likelihood
    /// of a reading is the product of the frequencies of its words, each divided by
    /// <paramref name="totalFrequency"/>, so a reading of fewer and more frequent words is first.
    /// A reading that is much less likely than the first one is left out.
    /// Returns an empty list if the text is not pinyin of words of the dictionary.
    /// </summary>
    public IReadOnlyList<IReadOnlyList<ChinesePinyinPart>> SplitPinyin(
        string pinyin,
        Func<string, int> getFrequency,
        double totalFrequency,
        int maxReadings)
    {
        var query = ParsePinyin(pinyin);
        int length = query.Letters.Length;
        var readings = new List<IReadOnlyList<ChinesePinyinPart>>();
        if (length == 0)
        {
            return readings;
        }

        EnsureIndexes();

        double logOfTotal = System.Math.Log(totalFrequency);
        var edges = new Dictionary<(int, int), PinyinWords>();

        // paths[i]: the best ways to split the letters from i to the end
        var paths = new List<PinyinPath>[length + 1];
        paths[length] = new List<PinyinPath> { new PinyinPath { End = length, RankAtEnd = -1 } };

        // In pinyin with spaces or tone numbers, a syllable that starts with a, o or e is written
        // apart from the syllable before it: "jia" is one syllable and not "ji" and "a".
        // Pinyin without any of them, such as "woaini", is split at any letter.
        bool hasBreaks = query.Breaks.Any(b => b);

        for (int start = length - 1; start >= 0; start--)
        {
            var found = new List<PinyinPath>();
            if (hasBreaks && start > 0 && !query.Breaks[start] && "aoe".IndexOf(query.Letters[start]) >= 0)
            {
                paths[start] = found;
                continue;
            }

            for (int end = start + 1; end <= length && end - start <= MaxLettersOfWord; end++)
            {
                if (paths[end].Count == 0)
                {
                    continue;
                }

                var words = FindWordsOfPart(query, start, end, getFrequency);
                if (words == null)
                {
                    continue;
                }

                edges[(start, end)] = words;
                double score = System.Math.Log(words.Frequency + 1) - logOfTotal;
                for (int rank = 0; rank < paths[end].Count; rank++)
                {
                    found.Add(new PinyinPath { Score = score + paths[end][rank].Score, End = end, RankAtEnd = rank });
                }
            }

            paths[start] = found.OrderByDescending(p => p.Score).Take(PathsPerLetter).ToList();
        }

        // Two ways to split can be the same text: 你好 + 吗 and 你 + 好 + 吗. The first one is returned.
        var texts = new HashSet<string>(StringComparer.Ordinal);
        for (int rank = 0; rank < paths[0].Count && readings.Count < maxReadings; rank++)
        {
            if (paths[0][rank].Score < paths[0][0].Score - MaxLogOfLikelihoodRatio)
            {
                break;
            }

            var parts = new List<ChinesePinyinPart>();
            int start = 0;
            int rankAtStart = rank;
            while (start < length)
            {
                var path = paths[start][rankAtStart];
                var words = edges[(start, path.End)];
                int startOfPart = start;
                int lettersOfPart = path.End - start;

                parts.Add(new ChinesePinyinPart(words.Words, pinyinOfEntry =>
                {
                    var parsed = ParsePinyin(pinyinOfEntry);
                    return parsed.Letters.Length == lettersOfPart &&
                        string.CompareOrdinal(parsed.Letters, 0, query.Letters, startOfPart, lettersOfPart) == 0 &&
                        IsMatch(query, startOfPart, parsed, parsed.GetTonesOfSyllables());
                }));

                start = path.End;
                rankAtStart = path.RankAtEnd;
            }

            if (texts.Add(string.Concat(parts.Select(p => p.Words[0]))))
            {
                readings.Add(parts);
            }
        }

        return readings;
    }

    // A reading that is this many times less likely than the first one is not returned: e to the power of 7 is about 1000.
    private const double MaxLogOfLikelihoodRatio = 7;

    // The last syllable of a sentence is often a particle in the neutral tone: "ba" at the end is 吧
    // and not the more frequent 把. The frequency of a particle at the end is multiplied by this.
    private const int ParticleFrequencyFactor = 10;

    // A word of one character that is only a name, such as 鄂 (È, another name of Hubei), is
    // rarely the syllable of a sentence: 饿 (è, hungry) is more likely. The frequency of such
    // a word is divided by this.
    private const int NameFrequencyDivisor = 100;

    // The frequency of a word is that of all its pronunciations together, and most of it is
    // the frequency of the first one: 说 is mostly shuō (to say) and rarely shuì, so "shui"
    // is more likely 水 (water). The frequency of a word for a pinyin that is not the one
    // of its first entry is divided by this.
    private const int OtherPinyinFrequencyDivisor = 10;

    private static readonly char[] vowelsOfKey = { 'a', 'e', 'i', 'o', 'u', 'v' };

    private bool IsFirstPinyin(string word, string key)
    {
        bool hasOtherPinyin = false;
        for (var line = lines[word]; line != null; line = line.Next)
        {
            if (GetPinyinKey(line.Pinyin) != key)
            {
                hasOtherPinyin = true;
                break;
            }
        }

        if (!hasOtherPinyin)
        {
            return true;
        }

        var entries = Lookup(word, followReference: false);
        return entries.Count == 0 || GetPinyinKey(entries[0].Pinyin) == key;
    }

    private PinyinWords FindWordsOfPart(ParsedPinyin query, int start, int end, Func<string, int> getFrequency)
    {
        var key = query.Letters.Substring(start, end - start);

        // The sounds without a vowel, such as "m" and "ng", and the letters of the alphabet are
        // not words of a sentence: "ma" is not "m" and "a".
        if (key.IndexOfAny(vowelsOfKey) < 0 || !wordsByPinyin.TryGetValue(key, out var words))
        {
            return null;
        }

        // not applied to a syllable that has a tone in the query
        bool canBeParticleAtEnd = end == query.Letters.Length && start > 0 && !HasTone(query, start, end);

        var found = new List<KeyValuePair<string, double>>();
        foreach (var word in words)
        {
            bool isMatch = false;
            bool isParticle = false;
            bool isName = true;

            // a word can have lines with another pinyin: 行 is xing2 and hang2
            for (var line = lines[word]; line != null; line = line.Next)
            {
                var parsed = ParsePinyin(line.Pinyin);
                if (parsed.Letters != key)
                {
                    continue;
                }

                var tones = parsed.GetTonesOfSyllables();
                if (IsMatch(query, start, parsed, tones))
                {
                    isMatch = true;
                    isParticle |= tones[0] == 5 && parsed.IsOneSyllable;
                    isName &= IsCapitalized(line.Pinyin);
                }
            }

            if (!isMatch)
            {
                continue;
            }

            double frequency = getFrequency(word);
            if (isName && word.Length == 1)
            {
                frequency /= NameFrequencyDivisor;
            }
            else if (!IsFirstPinyin(word, key))
            {
                frequency /= OtherPinyinFrequencyDivisor;
            }

            if (isParticle && canBeParticleAtEnd)
            {
                frequency *= ParticleFrequencyFactor;
            }

            found.Add(new KeyValuePair<string, double>(word, frequency));
        }

        if (found.Count == 0)
        {
            return null;
        }

        // OrderBy keeps the order of the dictionary for words with the same frequency
        found = found.OrderByDescending(f => f.Value).ToList();
        return new PinyinWords
        {
            Words = found.Select(f => f.Key).ToList(),
            Frequency = found[0].Value
        };
    }

    private static bool HasTone(ParsedPinyin query, int start, int end)
    {
        for (int i = start; i < end; i++)
        {
            if (query.Tones[i] != 0)
            {
                return true;
            }
        }

        return false;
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
