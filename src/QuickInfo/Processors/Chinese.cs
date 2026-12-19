using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using JiebaNet.Segmenter;
using static QuickInfo.NodeFactory;

namespace QuickInfo;

[Processor("Chinese", Order = 10)]
public class Chinese : IProcessor
{
    private JiebaSegmenter segmenter;
    private JiebaSegmenter Segmenter => segmenter ??= new JiebaSegmenter();

    // Resources\cedict_ts.u8 is a modified copy of CC-CEDICT. Only the simplified forms are used.
    // The entries of a word are displayed in the order of ChineseEntryKind, and entries of the
    // same kind in the order of the file: to change which meaning of a word is displayed first,
    // move its line in the file above the other lines of the word.
    private ChineseDictionary dictionary;
    private ChineseDictionary Dictionary
    {
        get
        {
            if (dictionary == null)
            {
                lock (this)
                {
                    if (dictionary != null)
                    {
                        return dictionary;
                    }

                    // The field is assigned after the dictionary is filled: another thread
                    // reads the field without the lock and must not get a dictionary that is being written.
                    dictionary = ChineseDictionary.Load(
                        Path.Combine(
                            Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location),
                            "Resources",
                            "cedict_ts.u8"));
                }
            }

            return dictionary;
        }
    }

    // In a text of several words, this many definitions are displayed for the other meanings of a word.
    private const int DefinitionsOfOtherMeaning = 3;

    public object GetResult(Query query)
    {
        if (query.IsHelp)
        {
            return HelpTable(
                ("我的房子很大", "Chinese text: the words, their pinyin and their meanings"),
                ("ni hao", "Chinese word by its pinyin, also ni3 hao3 or nǐ hǎo"),
                ("ni hao ma", "Pinyin of several words, also pinyin nihaoma"),
                ("pinyin shi", "Characters of one syllable"),
                ("hello in chinese", "Chinese word by its English meaning"));
        }

        string text = query.OriginalInputTrim;

        if (string.IsNullOrWhiteSpace(text) || text.Length > 1024)
        {
            return null;
        }

        // Text without a Chinese character can be pinyin, or an English word to translate.
        // The runs are null for pinyin with tone marks, which has letters that are not ASCII.
        var runs = GetChineseRuns(text);
        if (runs == null || runs.Count == 0)
        {
            return text.EnumerateCodePoints().Any(codePoint => IsChinese(codePoint)) ? null : FindWords(text);
        }

        var words = runs.SelectMany(SplitIntoWords).ToArray();

        var list = new List<object>();

        if (words.Length > 1)
        {
            // the pinyin of the whole text in one line, above the words
            list.Add(new Node
            {
                Kind = NodeKinds.Paragraph,
                Style = NodeStyles.Accent,
                Text = string.Join(" ", words.Select(GetPinyinOfWord))
            });
        }

        foreach (var word in words)
        {
            // A single word is displayed with all its entries, the most useful one first.
            // In a text, the first entry of each word is displayed in full and its other
            // meanings in current use in one line each. Obsolete meanings, names and
            // references to other words are left out.
            list.Add(CreateCard(word, Dictionary.Lookup(word), showAllEntries: words.Length == 1));
        }

        return list;
    }

    private static Node CreateCard(string word, IReadOnlyList<ChineseEntry> entries, bool showAllEntries, object footer = null)
    {
        var details = new List<object>();

        for (int i = 0; i < entries.Count; i++)
        {
            var entry = entries[i];
            if (i == 0 || showAllEntries)
            {
                AddEntry(details, entry);
            }
            else if (entry.Kind == ChineseEntryKind.Main)
            {
                AddShortEntry(details, entry);
            }
        }

        if (footer != null)
        {
            details.Add(footer);
        }

        var card = new Node
        {
            Text = word,
            Style = NodeStyles.Card
        };
        card[NodeStyles.HeaderStyle] = "charSample";

        if (details.Count > 0)
        {
            card.List = details;
        }

        return card;
    }

    /// <summary>
    /// The pinyin of the first entry of a word, with its syllables written together: "nǐhǎo".
    /// A word that the dictionary does not have is returned as it is.
    /// </summary>
    private string GetPinyinOfWord(string word)
    {
        var entries = Dictionary.Lookup(word);
        if (entries.Count == 0 || string.IsNullOrEmpty(entries[0].Pinyin))
        {
            return word;
        }

        return entries[0].Pinyin.Replace(" ", "");
    }

    // The most words that a search by pinyin or by an English meaning displays.
    private const int MaxFoundWords = 10;

    // pinyin shi, pinyin ni hao
    private static readonly System.Text.RegularExpressions.Regex pinyinQuery = new System.Text.RegularExpressions.Regex(
        @"^pinyin\s+(?<pinyin>.+)$",
        System.Text.RegularExpressions.RegexOptions.Compiled | System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    // hello in chinese, chinese for hello, how do you say hello in mandarin
    private static readonly System.Text.RegularExpressions.Regex englishQuery = new System.Text.RegularExpressions.Regex(
        @"^(?:(?:how (?:do you|to) say |what is )?(?<english>.+?) in (?:chinese|mandarin)\??|(?:chinese|mandarin)(?: word)? for (?<english>.+?))$",
        System.Text.RegularExpressions.RegexOptions.Compiled | System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    /// <summary>
    /// Finds Chinese words for a text without Chinese characters: by pinyin ("ni hao", "ni3 hao3",
    /// "nǐ hǎo", "pinyin shi") or by an English meaning ("hello in chinese").
    /// </summary>
    private object FindWords(string text)
    {
        if (text.Length > 60)
        {
            return null;
        }

        var match = englishQuery.Match(text);
        if (match.Success)
        {
            var english = match.Groups["english"].Value;
            var found = Dictionary.FindByDefinition(english);

            // The words with this as their first meaning, then the words with this as one of their
            // next three meanings, then the others. In each group the most frequent word first.
            var words = found
                .GroupBy(f => f.Key)
                .Select(g => new { Word = g.Key, Place = g.Min(f => f.Value) })
                .OrderBy(f => f.Place == 0 ? 0 : f.Place <= 3 ? 1 : f.Place < 100 ? 2 : 3)
                .ThenByDescending(f => GetFrequency(f.Word))
                .ThenBy(f => f.Word.Length)
                .Take(MaxFoundWords)
                .Select(f => f.Word)
                .ToArray();

            var key = ChineseDictionary.GetDefinitionKey(english);
            return CreateCards(words, entry => entry.Definitions.Any(d => d.Split(';').Any(meaning => ChineseDictionary.GetDefinitionKey(meaning) == key)));
        }

        string pinyin;

        // the text has the word "pinyin" or tones
        bool isMarkedAsPinyin = true;

        match = pinyinQuery.Match(text);
        if (match.Success)
        {
            pinyin = match.Groups["pinyin"].Value;
        }
        else
        {
            // Without the word "pinyin", text with tones is pinyin ("ni3 hao3", "nǐ hǎo"), and so are
            // two or more syllables without tones ("ni hao"). One syllable without a tone is not:
            // "men", "she" and "long" are English words.
            bool hasTone = text.Any(c => c > 0x7F) || System.Text.RegularExpressions.Regex.IsMatch(text, @"[a-zA-Z:][1-5](?![0-9])");
            bool isSyllables = text.IndexOf(' ') > 0 && text.All(c => c == ' ' || (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z'));
            if (!hasTone && !isSyllables)
            {
                return null;
            }

            if (!text.All(c => char.IsLetter(c) || c == ' ' || c == ':' || c == '\'' || (c >= '1' && c <= '5')))
            {
                return null;
            }

            pinyin = text;
            isMarkedAsPinyin = hasTone;
        }

        var byPinyin = Dictionary.FindByPinyin(pinyin)
            .OrderByDescending(GetFrequencyInSpeech)
            .ThenBy(w => w.Length)
            .Take(MaxFoundWords)
            .ToArray();

        if (byPinyin.Length == 0)
        {
            // no word has this pinyin: it can be the pinyin of several words
            return CanBePhrase(pinyin, isMarkedAsPinyin) ? FindPhrase(pinyin) : null;
        }

        var cards = CreateCards(byPinyin, entry => ChineseDictionary.HasPinyin(entry, pinyin));

        // The pinyin of a word can also be the pinyin of several words: "wo shi" is 卧室 (bedroom) and 我 + 是 (I am).
        if (CanBePhrase(pinyin, isMarkedAsPinyin))
        {
            var phrases = SplitPinyin(pinyin)
                .Where(reading => reading.Count > 1)
                .Select(GetText)
                .Where(phrase => !byPinyin.Contains(phrase))
                .ToArray();
            if (phrases.Length > 0)
            {
                cards.Add(CreateLinks("Also: ", phrases));
            }
        }

        return cards;
    }

    // The most readings of pinyin of several words that are displayed, and for each word
    // the most other words with the same pinyin.
    private const int MaxReadings = 4;
    private const int MaxOtherWords = 8;

    // English words that are also syllables of pinyin. Text of these words only, such as
    // "you can run", is not read as pinyin.
    private static readonly HashSet<string> englishSyllables = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "a", "an", "ban", "bang", "bin", "can", "den", "die", "fan", "gang", "gun", "ha", "hang", "he", "hen",
        "lie", "long", "man", "me", "men", "pan", "pen", "pie", "pin", "ran", "rang", "run", "sang", "she",
        "song", "sun", "tan", "tie", "you"
    };

    // Words of everyday speech. The frequencies of the segmenter were counted in written text, where
    // these words are rare: 你好 has 725 and 号码 has 980, so "ni hao ma" would be read as 你 + 号码
    // and not as 你好 + 吗. When words are found by pinyin, these words have the frequency below.
    private static readonly HashSet<string> spokenWords = new HashSet<string>(StringComparer.Ordinal)
    {
        "你好", "您好", "谢谢", "再见", "请问", "对不起", "没关系", "不客气", "早上好", "晚上好", "晚安"
    };

    private const int FrequencyOfSpokenWord = 100000;

    private static int GetFrequencyInSpeech(string word)
    {
        int frequency = GetFrequency(word);
        return spokenWords.Contains(word) ? System.Math.Max(frequency, FrequencyOfSpokenWord) : frequency;
    }

    /// <summary>
    /// Returns true if the text is split into words as pinyin. Text with the word "pinyin" or
    /// with tones always is. Without them, every word of the text has to be one syllable
    /// ("ni hao ma"): "name date" is na me da te, and is not read as pinyin.
    /// </summary>
    private bool CanBePhrase(string pinyin, bool isMarkedAsPinyin)
    {
        if (isMarkedAsPinyin)
        {
            return true;
        }

        var syllables = pinyin.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        return syllables.All(Dictionary.IsSyllable) && !syllables.All(englishSyllables.Contains);
    }

    private IReadOnlyList<IReadOnlyList<ChinesePinyinPart>> SplitPinyin(string pinyin)
    {
        return Dictionary.SplitPinyin(pinyin, GetFrequencyInSpeech, WordDictionary.Instance.Total, MaxReadings);
    }

    // the first word of each part
    private static string GetText(IReadOnlyList<ChinesePinyinPart> reading)
    {
        return string.Concat(reading.Select(part => part.Words[0]));
    }

    /// <summary>
    /// Finds the words of pinyin that no single word has: "ni hao ma", "wo3 ai4 ni3", "pinyin nihaoma".
    /// The most likely reading is displayed with a card for each of its words, and the other
    /// readings as links.
    /// </summary>
    private object FindPhrase(string pinyin)
    {
        var readings = SplitPinyin(pinyin);
        if (readings.Count == 0)
        {
            return null;
        }

        var parts = readings[0];
        var words = parts.Select(p => p.Words[0]).ToArray();

        // the entries of each word, the entry with the pinyin of the query first
        var entries = parts
            .Select(p => Dictionary.Lookup(p.Words[0]).OrderBy(e => p.IsPinyinOf(e) ? 0 : 1).ToArray())
            .ToArray();

        var list = new List<object>
        {
            Answer(string.Concat(words)),
            new Node
            {
                Kind = NodeKinds.Paragraph,
                Style = NodeStyles.Accent,
                Text = string.Join(" ", entries.Select((e, i) => e.Length == 0 ? words[i] : e[0].Pinyin.Replace(" ", "")))
            }
        };

        if (readings.Count > 1)
        {
            list.Add(CreateLinks("Also: ", readings.Skip(1).Select(GetText)));
        }

        for (int i = 0; i < parts.Count; i++)
        {
            // the other words with the pinyin of this part: 马, 妈 and 嘛 for the "ma" of 吗
            var others = parts[i].Words
                .Skip(1)
                .Where(w => GetFrequency(w) > 0)
                .Take(MaxOtherWords)
                .ToArray();
            var footer = others.Length > 0 ? CreateLinks("Same pinyin: ", others) : null;
            list.Add(CreateCard(words[i], entries[i], showAllEntries: parts.Count == 1, footer));
        }

        return list;
    }

    /// <summary>
    /// A line of words. A click on a word looks it up.
    /// </summary>
    private static Node CreateLinks(string label, IEnumerable<string> words)
    {
        var line = new List<object> { Label(label) };
        foreach (var word in words)
        {
            if (line.Count > 1)
            {
                line.Add(Label(" "));
            }

            line.Add(SearchLink(word));
        }

        return new Node
        {
            Kind = NodeKinds.Paragraph,
            List = line
        };
    }

    /// <summary>
    /// A card for each word, with the entries of the word that were searched for before its other entries.
    /// </summary>
    private List<object> CreateCards(string[] words, Func<ChineseEntry, bool> isFoundEntry)
    {
        if (words.Length == 0)
        {
            return null;
        }

        var list = new List<object>();
        foreach (var word in words)
        {
            // OrderBy keeps the order of the entries that are equal in this respect
            var entries = Dictionary.Lookup(word).OrderBy(e => isFoundEntry(e) ? 0 : 1).ToArray();
            list.Add(CreateCard(word, entries, showAllEntries: words.Length == 1));
        }

        return list;
    }

    /// <summary>
    /// How often a word is used, from the word list of the segmenter. 0 for a word that the list does not have.
    /// </summary>
    private static int GetFrequency(string word)
    {
        return WordDictionary.Instance.GetFreqOrDefault(word);
    }

    private static void AddEntry(List<object> details, ChineseEntry entry)
    {
        if (!string.IsNullOrEmpty(entry.Pinyin))
        {
            details.Add(Accent(entry.Pinyin));
        }

        if (entry.Definitions.Count == 1)
        {
            details.Add(Answer(entry.Definitions[0]));
        }
        else
        {
            var bullets = new Node
            {
                List = entry.Definitions,
                Style = NodeStyles.BulletList
            };
            details.Add(bullets);
        }
    }

    private static void AddShortEntry(List<object> details, ChineseEntry entry)
    {
        var definitions = string.Join("; ", entry.Definitions.Take(DefinitionsOfOtherMeaning));
        if (entry.Definitions.Count > DefinitionsOfOtherMeaning)
        {
            definitions += "; …";
        }

        var line = new Node
        {
            Kind = NodeKinds.Paragraph,
            List = new object[]
            {
                Accent(entry.Pinyin),
                Label(" " + definitions)
            }
        };
        details.Add(line);
    }

    /// <summary>
    /// Returns the runs of Chinese characters in the text. Punctuation, spaces, digits and
    /// Latin letters end a run and are left out. Returns null if the text has a letter
    /// of another script, such as Japanese kana.
    /// </summary>
    private static List<string> GetChineseRuns(string text)
    {
        var runs = new List<string>();
        int runStart = -1;

        for (int i = 0; i < text.Length; i++)
        {
            // An ideograph outside the Basic Multilingual Plane is two chars, a surrogate pair.
            int codePoint = text[i];
            int length = 1;
            if (char.IsSurrogatePair(text, i))
            {
                codePoint = char.ConvertToUtf32(text, i);
                length = 2;
            }

            if (IsChinese(codePoint))
            {
                if (runStart == -1)
                {
                    runStart = i;
                }
            }
            else
            {
                if (length == 2 || !IsSeparator(text[i]))
                {
                    return null;
                }

                if (runStart != -1)
                {
                    runs.Add(text.Substring(runStart, i - runStart));
                    runStart = -1;
                }
            }

            i += length - 1;
        }

        if (runStart != -1)
        {
            runs.Add(text.Substring(runStart));
        }

        return runs;
    }

    private static bool IsSeparator(char c)
    {
        if (c < 0x80)
        {
            // ASCII: spaces, punctuation, digits and Latin letters, as in 我用iPhone
            return true;
        }

        return char.IsPunctuation(c) || char.IsWhiteSpace(c) || char.IsSymbol(c) || char.IsDigit(c);
    }

    private IEnumerable<string> SplitIntoWords(string text)
    {
        if (Dictionary.Contains(text))
        {
            return [text];
        }

        var words = Segmenter.Cut(text).ToArray();
        words = JoinSurrogatePairs(words).ToArray();
        words = SplitFurther(words).ToArray();
        words = RecombineIntoLongerWords(words).ToArray();
        return words;
    }

    /// <summary>
    /// The segmenter returns the two chars of an ideograph outside the Basic Multilingual Plane
    /// as two words. This joins them into one word again.
    /// </summary>
    private static IEnumerable<string> JoinSurrogatePairs(IReadOnlyList<string> words)
    {
        for (int i = 0; i < words.Count; i++)
        {
            var word = words[i];
            while (word.Length > 0 &&
                char.IsHighSurrogate(word[word.Length - 1]) &&
                i + 1 < words.Count &&
                words[i + 1].Length > 0 &&
                char.IsLowSurrogate(words[i + 1][0]))
            {
                word += words[i + 1];
                i++;
            }

            yield return word;
        }
    }

    private IEnumerable<string> SplitFurther(IReadOnlyList<string> words)
    {
        for (int i = 0; i < words.Count; i++)
        {
            var word = words[i];

            if (word.Length > 1 &&
                !Dictionary.Contains(word) &&
                word.All(ch => Dictionary.Contains(ch.ToString())))
            {
                foreach (var ch in word)
                {
                    yield return ch.ToString();
                }

                continue;
            }

            yield return word;
        }
    }

    private IEnumerable<string> RecombineIntoLongerWords(IReadOnlyList<string> words)
    {
        for (int i = 0; i < words.Count; i++)
        {
            var word = words[i];
            for (int j = i + 1; j < words.Count; j++)
            {
                var candidate = word + words[j];
                if (Dictionary.Contains(candidate))
                {
                    word = candidate;
                    i++;
                }
                else
                {
                    break;
                }
            }

            yield return word;
        }
    }

    public static bool IsChinese(char c)
    {
        return IsChinese((int)c);
    }

    public static bool IsChinese(int code)
    {
        // CJK Unified Ideographs (Common Chinese characters)
        if (code >= 0x4E00 && code <= 0x9FFF)
        {
            return true;
        }

        // CJK Unified Ideographs Extension A
        if (code >= 0x3400 && code <= 0x4DBF)
        {
            return true;
        }

        // CJK Unified Ideographs Extension B - F and I (less common, surrogate pairs needed)
        if (code >= 0x20000 && code <= 0x2EE5F)
        {
            return true;
        }

        // CJK Unified Ideographs Extension G, H and J
        if (code >= 0x30000 && code <= 0x3347F)
        {
            return true;
        }

        // CJK Compatibility Ideographs
        if (code >= 0xF900 && code <= 0xFAFF)
        {
            return true;
        }

        // CJK Radicals Supplement
        if (code >= 0x2E80 && code <= 0x2EFF)
        {
            return true;
        }

        // Kangxi Radicals
        if (code >= 0x2F00 && code <= 0x2FDF)
        {
            return true;
        }

        return false;
    }
}