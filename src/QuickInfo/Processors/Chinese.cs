using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using CedictParserLib;
using JiebaNet.Segmenter;
using static QuickInfo.NodeFactory;

namespace QuickInfo;

public class Chinese : IProcessor
{
    private JiebaSegmenter segmenter;
    private JiebaSegmenter Segmenter => segmenter ??= new JiebaSegmenter();

    private Dictionary<string, CedictEntry> dictionary;
    private Dictionary<string, CedictEntry> Dictionary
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
                    var entries = new Dictionary<string, CedictEntry>();

                    using var parser = new CedictParser(
                        Path.Combine(
                            Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location),
                            "Resources",
                            "cedict_ts.u8"));

                    foreach (var entry in parser.ReadToEnd())
                    {
                        if (entry.Simplified != null)
                        {
                            entries[entry.Simplified] = entry;
                        }

                        if (entry.Traditional != null && entry.Traditional != entry.Simplified)
                        {
                            entries[entry.Traditional] = entry;
                        }
                    }

                    dictionary = entries;
                }
            }

            return dictionary;
        }
    }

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

        // ignore commas
        text = text.Replace("，", "");
        text = text.Replace("。", "");

        if (text.Length == 0)
        {
            return null;
        }

        for (int i = 0; i < text.Length; i++)
        {
            // An ideograph outside the Basic Multilingual Plane is two chars, a surrogate pair.
            int codePoint = text[i];
            if (char.IsSurrogatePair(text, i))
            {
                codePoint = char.ConvertToUtf32(text, i);
                i++;
            }

            if (!IsChinese(codePoint))
            {
                return null;
            }
        }

        var words = SplitIntoWords(text);

        var list = new List<object>();

        foreach (var word in words)
        {
            var details = new List<object>();
            if (Dictionary.TryGetValue(word, out var entry))
            {
                if (entry.Pinyin != null)
                {
                    details.Add(Accent(entry.Pinyin));
                }

                if (entry.Definitions != null && entry.Definitions.Length > 0)
                {
                    if (entry.Definitions.Length == 1)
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

    private IEnumerable<string> SplitIntoWords(string text)
    {
        if (Dictionary.ContainsKey(text))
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
                !Dictionary.ContainsKey(word) &&
                word.All(ch => Dictionary.ContainsKey(ch.ToString())))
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
                if (Dictionary.ContainsKey(candidate))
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