using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using JiebaNet.Segmenter;
using static QuickInfo.NodeFactory;

namespace QuickInfo;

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
                ("我的房子很大", "Chinese"));
        }

        string text = query.OriginalInputTrim;

        if (string.IsNullOrWhiteSpace(text) || text.Length > 1024)
        {
            return null;
        }

        var runs = GetChineseRuns(text);
        if (runs == null || runs.Count == 0)
        {
            return null;
        }

        var words = runs.SelectMany(SplitIntoWords).ToArray();

        var list = new List<object>();

        foreach (var word in words)
        {
            var entries = Dictionary.Lookup(word);
            var details = new List<object>();

            for (int i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];

                // A single word is displayed with all its entries, the most useful one first.
                // In a text, the first entry of each word is displayed in full and its other
                // meanings in current use in one line each. Obsolete meanings, names and
                // references to other words are left out.
                if (i == 0 || words.Length == 1)
                {
                    AddEntry(details, entry);
                }
                else if (entry.Kind == ChineseEntryKind.Main)
                {
                    AddShortEntry(details, entry);
                }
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

            list.Add(card);
        }

        return list;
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