using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;

namespace QuickInfo.Tests
{
    public class ChineseDictionaryTests
    {
        private static ChineseDictionary Read(params string[] lines)
        {
            return ChineseDictionary.Read(new StringReader(string.Join("\r\n", lines)));
        }

        [Theory]
        [InlineData("ni3 hao3", "nǐ hǎo")]
        [InlineData("Zhong1 guo2", "Zhōng guó")]
        [InlineData("de5", "de")]
        [InlineData("lu:4", "lǜ")]
        [InlineData("nu:3 ren2", "nǚ rén")]
        [InlineData("lu:e4", "lüè")]
        [InlineData("xue2", "xué")]
        [InlineData("liu2", "liú")]
        [InlineData("dui4", "duì")]
        [InlineData("gou3", "gǒu")]
        [InlineData("xiong2", "xióng")]
        [InlineData("guai4", "guài")]
        [InlineData("E4", "È")]
        [InlineData("r5", "r")]
        [InlineData("ng2", "ńg")]
        [InlineData("wang4bu5liao3", "wàngbuliǎo")]
        [InlineData("san1 C", "sān C")]
        [InlineData("H2", "H2")]
        [InlineData("", "")]
        public void PinyinIsWrittenWithToneMarks(string numbered, string expected)
        {
            Assert.Equal(expected, ChineseDictionary.ToToneMarks(numbered));
        }

        [Fact]
        public void TraditionalFormIsRemovedFromDefinition()
        {
            Assert.Equal(
                "person; people; CL:个[gè],位[wèi]",
                ChineseDictionary.CleanText("person; people; CL:個|个[ge4],位[wei4]"));
        }

        [Fact]
        public void WordIsFoundBySimplifiedFormOnly()
        {
            var dictionary = Read(
                "# comment",
                "後 后 [hou4] /back/behind/",
                "著 着 [zhe5] /aspect particle/",
                "著 著 [zhu4] /to write/");

            Assert.Equal("back", dictionary.Lookup("后").Single().Definitions[0]);
            Assert.Empty(dictionary.Lookup("後"));

            // 著 is the traditional form of 着 and a simplified word of its own.
            Assert.Equal("to write", dictionary.Lookup("著").Single().Definitions[0]);
        }

        [Fact]
        public void EntriesAreInFileOrder()
        {
            var dictionary = Read(
                "吧 吧 [ba5] /(modal particle)/",
                "一 一 [yi1] /one/",
                "吧 吧 [ba1] /bar (loanword)/");

            var entries = dictionary.Lookup("吧");
            Assert.Equal(new[] { "ba", "bā" }, entries.Select(e => e.Pinyin));
        }

        [Fact]
        public void VariantOfTheSameWordIsLeftOut()
        {
            var dictionary = Read(
                "只 只 [zhi1] /variant of 隻|只[zhi1]/",
                "只 只 [zhi3] /only; merely; just/",
                "祇 只 [zhi3] /variant of 只[zhi3]/",
                "隻 只 [zhi1] /classifier for birds/");

            var entries = dictionary.Lookup("只");
            Assert.Equal(new[] { "only; merely; just", "classifier for birds" }, entries.Select(e => e.Definitions[0]));
        }

        [Fact]
        public void NamesAndReferencesAreAfterMeanings()
        {
            var dictionary = Read(
                "都 都 [Du1] /surname Du/",
                "行 行 [heng2] /used in 道行[dao4heng2]/",
                "都 都 [dou1] /all; both/",
                "中 中 [Zhong1] /(bound form) China; Chinese/",
                "中 中 [zhong1] /within; among/",
                "行 行 [xing2] /to walk/",
                "那 那 [na3] /variant of 哪[na3]/",
                "那 那 [na4] /that/",
                "吧 吧 [bia1] /(onom.) smack!/",
                "吧 吧 [ba5] /(modal particle)/",
                "听 听 [yin3] /smile (archaic)/",
                "聽 听 [ting1] /to listen/",
                "南 南 [na1] /used in 南無|南无[na1mo2]/Taiwan pr. [na2]/",
                "南 南 [nan2] /south/");

            Assert.Equal(new[] { ChineseEntryKind.Main, ChineseEntryKind.Name }, dictionary.Lookup("都").Select(e => e.Kind));
            Assert.Equal(new[] { ChineseEntryKind.Main, ChineseEntryKind.Name }, dictionary.Lookup("中").Select(e => e.Kind));
            Assert.Equal(new[] { ChineseEntryKind.Main, ChineseEntryKind.Reference }, dictionary.Lookup("行").Select(e => e.Kind));
            Assert.Equal(new[] { ChineseEntryKind.Main, ChineseEntryKind.Reference }, dictionary.Lookup("那").Select(e => e.Kind));
            Assert.Equal(new[] { ChineseEntryKind.Main, ChineseEntryKind.Secondary }, dictionary.Lookup("吧").Select(e => e.Kind));
            Assert.Equal(new[] { ChineseEntryKind.Main, ChineseEntryKind.Secondary }, dictionary.Lookup("听").Select(e => e.Kind));
            Assert.Equal(new[] { ChineseEntryKind.Main, ChineseEntryKind.Reference }, dictionary.Lookup("南").Select(e => e.Kind));
        }

        [Fact]
        public void ProperNameOfWordWithoutOtherEntriesIsMain()
        {
            var dictionary = Read("中國 中国 [Zhong1 guo2] /China/");
            Assert.Equal(ChineseEntryKind.Main, dictionary.Lookup("中国").Single().Kind);
        }

        [Fact]
        public void MeaningThatAlsoIsVariantIsKeptInFileOrder()
        {
            // "variant of" at the end of an entry does not move the entry down.
            var dictionary = Read(
                "喝 喝 [he1] /to drink/variant of 嗬[he1]/",
                "喝 喝 [he4] /to shout/");

            Assert.Equal("to drink", dictionary.Lookup("喝")[0].Definitions[0]);
        }

        [Fact]
        public void ReferenceToTheSameWordIsLeftOutOfDefinitions()
        {
            var dictionary = Read("裡 里 [li3] /inside/interior/also written 裏|里[li3]/");
            Assert.Equal(new[] { "inside", "interior" }, dictionary.Lookup("里").Single().Definitions);
        }

        [Fact]
        public void EqualEntriesOfTwoTraditionalFormsAreDisplayedOnce()
        {
            var dictionary = Read(
                "那裏 那里 [na4 li5] /there; that place/",
                "那裡 那里 [na4 li5] /there; that place/");

            Assert.Single(dictionary.Lookup("那里"));
        }

        [Fact]
        public void DefinitionsOfReferencedWordAreAdded()
        {
            var dictionary = Read(
                "湖北 湖北 [Hu2 bei3] /see 湖北省[Hu2bei3 Sheng3]/",
                "湖北省 湖北省 [Hu2 bei3 Sheng3] /Hubei Province/",
                "箇 箇 [ge4] /variant of 個|个[ge4]/",
                "個 个 [ge3] /used in 自個兒|自个儿[zi4 ge3 r5]/",
                "個 个 [ge4] /classifier/");

            Assert.Equal(new[] { "see 湖北省[Húběi Shěng]", "Hubei Province" }, dictionary.Lookup("湖北").Single().Definitions);

            // the entry with the pinyin of the reference is used
            Assert.Equal(new[] { "variant of 个[gè]", "classifier" }, dictionary.Lookup("箇").Single().Definitions);
        }

        [Fact]
        public void UnknownWordHasNoEntries()
        {
            var dictionary = Read("一 一 [yi1] /one/");
            Assert.Empty(dictionary.Lookup("二"));
            Assert.Empty(dictionary.Lookup(null));
            Assert.False(dictionary.Contains("二"));
            Assert.True(dictionary.Contains("一"));
        }

        private static ChineseDictionary ReadWordsOfPhrases()
        {
            return Read(
                "你 你 [ni3] /you/",
                "好 好 [hao3] /good/",
                "好 好 [hao4] /to be fond of/",
                "你好 你好 [ni3 hao3] /hello/",
                "嗎 吗 [ma5] /(question particle)/",
                "馬 马 [ma3] /horse/",
                "號碼 号码 [hao4 ma3] /number/",
                "把 把 [ba3] /to hold/",
                "吧 吧 [ba5] /(modal particle)/",
                "走 走 [zou3] /to walk/",
                "說 说 [shuo1] /to say/",
                "說 说 [shui4] /to persuade/",
                "水 水 [shui3] /water/",
                "鄂 鄂 [E4] /abbr. for Hubei/",
                "餓 饿 [e4] /hungry/",
                "呣 呣 [m2] /interjection/",
                "啊 啊 [a5] /(modal particle)/",
                "西 西 [xi1] /west/",
                "安 安 [an1] /calm/",
                "先 先 [xian1] /first/");
        }

        private static readonly Dictionary<string, int> frequencies = new Dictionary<string, int>
        {
            ["你"] = 200000,
            ["好"] = 90000,
            ["你好"] = 100000,
            ["吗"] = 20000,
            ["马"] = 19000,
            ["号码"] = 1000,
            ["把"] = 100000,
            ["吧"] = 25000,
            ["走"] = 30000,
            ["说"] = 200000,
            ["水"] = 30000,
            ["鄂"] = 5000,
            ["饿"] = 2000,
            ["啊"] = 20000,
            ["西"] = 5000000,
            ["安"] = 5000000,
            ["先"] = 5
        };

        /// <summary>
        /// The readings of the pinyin, each as its words: "你好 吗".
        /// </summary>
        private static string[] Split(string pinyin)
        {
            return ReadWordsOfPhrases()
                .SplitPinyin(pinyin, word => frequencies.TryGetValue(word, out int frequency) ? frequency : 0, 60000000, 4)
                .Select(reading => string.Join(" ", reading.Select(part => part.Words[0])))
                .ToArray();
        }

        [Fact]
        public void PinyinIsSplitIntoWords()
        {
            // The reading with the more frequent words is first. 你 + 好 + 吗 is the same text as 你好 + 吗.
            Assert.Equal(new[] { "你好 吗", "你 号码" }, Split("ni hao ma"));
            Assert.Equal(new[] { "你好 吗", "你 号码" }, Split("nihaoma"));
            Assert.Equal(new[] { "你好 吗", "你 号码" }, Split("Ni Hao Ma"));

            Assert.Empty(Split("ni hao x"));
            Assert.Empty(Split("hello"));
            Assert.Empty(Split(""));
        }

        [Fact]
        public void TonesOfPinyinAreThoseOfWord()
        {
            // 号码 is hao4 ma3
            Assert.Equal(new[] { "你好 吗" }, Split("ni3 hao3 ma"));
            Assert.Equal(new[] { "你好 吗" }, Split("nǐ hǎo ma"));
            Assert.Equal(new[] { "你好 马", "你 号码" }, Split("ni hao ma3"));
            Assert.Equal(new[] { "你 号码", "你 好 马" }, Split("ni hao4 ma3"));
            Assert.Equal(new[] { "你 号码", "你 好 马" }, Split("nǐhàomǎ"));
            Assert.Empty(Split("ni1 hao3 ma5"));
        }

        [Fact]
        public void SyllableOfQueryIsNotSplit()
        {
            // "m" has no vowel and is not a word of a sentence: "ma" is not 呣 + 啊
            Assert.Equal(new[] { "吗" }, Split("ma"));

            // "xian" is one syllable in text with spaces, where "xi an" is written apart
            Assert.Equal(new[] { "你 先" }, Split("ni xian"));
            Assert.Equal(new[] { "你 西 安" }, Split("ni xi an"));
            Assert.Equal(new[] { "你 西 安" }, Split("ni xi'an"));

            // text without spaces is split at any letter
            Assert.Equal(new[] { "你 西 安" }, Split("nixian"));
        }

        [Fact]
        public void MostLikelyWordOfPinyinIsFirst()
        {
            // a particle at the end, and not in another place or with a tone
            Assert.Equal(new[] { "走 吧" }, Split("zou ba"));
            Assert.Equal(new[] { "把 走" }, Split("ba zou"));
            Assert.Equal(new[] { "走 把" }, Split("zou ba3"));

            // 说 is more frequent than 水, but "shui" is not the pinyin of its first entry
            Assert.Equal(new[] { "水" }, Split("shui"));

            // 鄂 is more frequent than 饿, but it is only a name
            Assert.Equal(new[] { "你 饿" }, Split("ni e"));
        }

        [Fact]
        public void PartOfPinyinHasWordsAndEntries()
        {
            var dictionary = ReadWordsOfPhrases();
            IReadOnlyList<ChinesePinyinPart> GetParts(string pinyin)
            {
                return dictionary.SplitPinyin(pinyin, word => frequencies.TryGetValue(word, out int frequency) ? frequency : 0, 60000000, 4)[0];
            }

            // every word with the pinyin of the part, the most frequent one first
            Assert.Equal(new[] { "吗", "马" }, GetParts("ma")[0].Words);

            // with a tone, only the words with this tone
            var parts = GetParts("ni hao4 ma5");
            Assert.Equal(new[] { "你", "好", "吗" }, parts.Select(part => part.Words[0]));
            Assert.Equal(new[] { "吗" }, parts[2].Words);

            // the entry of 好 with the tone of the query
            Assert.Equal(new[] { false, true }, dictionary.Lookup("好").Select(parts[1].IsPinyinOf));
        }

        [Theory]
        [InlineData("hao", true)]
        [InlineData("hao3", true)]
        [InlineData("Hǎo", true)]
        [InlineData("nihao", false)]
        [InlineData("x", false)]
        [InlineData("", false)]
        public void TextIsSyllable(string text, bool expected)
        {
            Assert.Equal(expected, ReadWordsOfPhrases().IsSyllable(text));
        }
    }

    /// <summary>
    /// Tests of Resources\cedict_ts.u8, the modified copy of CC-CEDICT.
    /// </summary>
    public class ChineseCommonWordsTests
    {
        private static readonly ChineseDictionary dictionary = ChineseDictionary.Load(
            Path.Combine(
                Path.GetDirectoryName(typeof(Chinese).Assembly.Location),
                "Resources",
                "cedict_ts.u8"));

        private static readonly Chinese processor = new Chinese();

        private static string Get(string query)
        {
            var result = processor.GetResult(new Query(query));
            if (result == null)
            {
                return null;
            }

            var texts = new List<string>();
            Collect(result, texts);
            return string.Join("|", texts);
        }

        private static void Collect(object item, List<string> texts)
        {
            if (item is string text)
            {
                texts.Add(text);
            }
            else if (item is Node node)
            {
                if (node.Text != null)
                {
                    texts.Add(node.Text);
                }

                if (node.List != null)
                {
                    foreach (var child in node.List)
                    {
                        Collect(child, texts);
                    }
                }
            }
            else if (item is IEnumerable<object> list)
            {
                foreach (var child in list)
                {
                    Collect(child, texts);
                }
            }
        }

        /// <summary>
        /// The first entry of a common word is its most frequent meaning.
        /// </summary>
        [Theory]
        [InlineData("了", "le", "completed action marker")]
        [InlineData("的", "de", "possessive particle")]
        [InlineData("是", "shì", "to be")]
        [InlineData("在", "zài", "at; in; on")]
        [InlineData("和", "hé", "and")]
        [InlineData("吧", "ba", "modal particle")]
        [InlineData("吗", "ma", "question particle")]
        [InlineData("呢", "ne", "particle")]
        [InlineData("着", "zhe", "aspect particle")]
        [InlineData("都", "dōu", "all")]
        [InlineData("还", "hái", "still")]
        [InlineData("说", "shuō", "to speak")]
        [InlineData("要", "yào", "to want")]
        [InlineData("看", "kàn", "to see")]
        [InlineData("行", "xíng", "to walk")]
        [InlineData("只", "zhǐ", "only")]
        [InlineData("后", "hòu", "back")]
        [InlineData("里", "lǐ", "inside")]
        [InlineData("干", "gàn", "to do")]
        [InlineData("面", "miàn", "face")]
        [InlineData("几", "jǐ", "how much")]
        [InlineData("云", "yún", "cloud")]
        [InlineData("听", "tīng", "to listen")]
        [InlineData("当", "dāng", "to be")]
        [InlineData("给", "gěi", "to give")]
        [InlineData("打", "dǎ", "to hit")]
        [InlineData("得", "de", "structural particle")]
        [InlineData("好", "hǎo", "good")]
        [InlineData("会", "huì", "can")]
        [InlineData("中", "zhōng", "within")]
        [InlineData("于", "yú", "in; at; on")]
        [InlineData("那", "nà", "that")]
        [InlineData("这", "zhè", "this")]
        [InlineData("你", "nǐ", "you")]
        [InlineData("它", "tā", "it")]
        [InlineData("没", "méi", "have not")]
        [InlineData("重", "zhòng", "heavy")]
        [InlineData("长", "cháng", "long")]
        [InlineData("更", "gèng", "more")]
        [InlineData("正", "zhèng", "straight")]
        [InlineData("号", "hào", "ordinal number")]
        [InlineData("别", "bié", "don't")]
        [InlineData("被", "bèi", "passive voice")]
        [InlineData("或", "huò", "or")]
        [InlineData("才", "cái", "then and only then")]
        [InlineData("老", "lǎo", "old")]
        [InlineData("所", "suǒ", "place")]
        [InlineData("话", "huà", "spoken words")]
        [InlineData("跟", "gēn", "to follow")]
        [InlineData("把", "bǎ", "to hold")]
        [InlineData("台", "tái", "platform")]
        [InlineData("钟", "zhōng", "bell")]
        [InlineData("系", "xì", "system")]
        [InlineData("丑", "chǒu", "shameful")]
        [InlineData("价", "jià", "price")]
        [InlineData("脏", "zāng", "dirty")]
        [InlineData("咸", "xián", "salted")]
        [InlineData("愿", "yuàn", "wish")]
        [InlineData("斗", "dòu", "to fight")]
        [InlineData("仆", "pú", "servant")]
        [InlineData("筑", "zhù", "to build")]
        [InlineData("么", "me", "suffix")]
        [InlineData("啊", "a", "modal particle")]
        [InlineData("哦", "ò", "oh")]
        [InlineData("嗯", "en", "approval")]
        [InlineData("呀", "ya", "particle")]
        [InlineData("嘛", "ma", "modal particle")]
        [InlineData("呗", "bei", "modal particle")]
        [InlineData("咳", "ké", "cough")]
        [InlineData("喝", "hē", "to drink")]
        [InlineData("强", "qiáng", "strong")]
        [InlineData("觉", "jué", "to feel")]
        [InlineData("累", "lèi", "tired")]
        [InlineData("落", "luò", "to fall")]
        [InlineData("折", "zhé", "to break")]
        [InlineData("禁", "jìn", "to prohibit")]
        [InlineData("结", "jié", "knot")]
        [InlineData("约", "yuē", "appointment")]
        [InlineData("称", "chēng", "to weigh")]
        [InlineData("占", "zhàn", "to take possession")]
        [InlineData("作", "zuò", "to do")]
        [InlineData("差", "chà", "different")]
        [InlineData("南", "nán", "south")]
        [InlineData("上", "shàng", "up")]
        [InlineData("年", "nián", "year")]
        [InlineData("也", "yě", "also")]
        [InlineData("为", "wéi", "as")]
        [InlineData("与", "yǔ", "and")]
        [InlineData("过", "guò", "to cross")]
        [InlineData("并", "bìng", "and")]
        [InlineData("向", "xiàng", "towards")]
        [InlineData("将", "jiāng", "will")]
        [InlineData("从", "cóng", "from")]
        [InlineData("时", "shí", "o'clock")]
        [InlineData("个", "gè", "classifier")]
        [InlineData("以", "yǐ", "to use")]
        [InlineData("最", "zuì", "most")]
        [InlineData("日", "rì", "sun")]
        [InlineData("新", "xīn", "new")]
        [InlineData("比", "bǐ", "to compare")]
        [InlineData("东西", "dōng xi", "thing")]
        [InlineData("便宜", "pián yi", "cheap")]
        [InlineData("大夫", "dài fu", "doctor")]
        [InlineData("地方", "dì fang", "area")]
        [InlineData("结果", "jié guǒ", "outcome")]
        [InlineData("关系", "guān xi", "relation")]
        public void MostUsefulMeaningIsFirst(string word, string pinyin, string firstDefinition)
        {
            var entry = dictionary.Lookup(word)[0];
            Assert.Equal(pinyin, entry.Pinyin);
            Assert.Contains(firstDefinition, entry.Definitions[0]);
            Assert.Equal(ChineseEntryKind.Main, entry.Kind);
        }

        [Theory]
        [InlineData("你")]
        [InlineData("它")]
        [InlineData("是")]
        [InlineData("关系")]
        [InlineData("那里")]
        public void WordHasOneEntry(string word)
        {
            Assert.Single(dictionary.Lookup(word));
        }

        [Fact]
        public void WordThatOnlyRefersToAnotherWordHasItsDefinitions()
        {
            var definitions = dictionary.Lookup("湖北").Single().Definitions;
            Assert.Contains(definitions, d => d.StartsWith("Hubei Province"));
        }

        [Fact]
        public void DefinitionsHaveNoTraditionalFormsAndNoToneNumbers()
        {
            foreach (var word in new[] { "人", "的", "了", "打", "钟", "别", "被", "个", "话", "么" })
            {
                foreach (var entry in dictionary.Lookup(word))
                {
                    foreach (var definition in entry.Definitions)
                    {
                        Assert.DoesNotContain("|", definition);
                        Assert.DoesNotMatch(@"\[[^\]]*[a-z][1-5]", definition);
                    }
                }
            }

            Assert.Contains("CL:个[gè],位[wèi]", dictionary.Lookup("人")[0].Definitions);
        }

        [Fact]
        public void SingleWordIsDisplayedWithAllEntries()
        {
            var result = Get("行");
            Assert.StartsWith("行|xíng|", result);
            Assert.Contains("|háng|", result);
            Assert.Contains("used in 道行[dàohéng]", result);
        }

        [Fact]
        public void TextIsDisplayedWithShortOtherMeanings()
        {
            // 面 is "face" and "noodles": both are displayed, the second in one line.
            // the first line is the pinyin of the whole text
            var result = Get("我吃面");
            Assert.StartsWith("wǒ chī miàn|我|wǒ|I; me; my|吃|chī|", result);
            Assert.Contains("|面|miàn|face|", result);
            Assert.Contains("|miàn| flour; noodles; ", result);
        }

        [Theory]
        [InlineData("你好，世界！", "nǐhǎo shìjiè|你好|nǐ hǎo|", "|世界|shì jiè|")]
        [InlineData("你好吗？", "nǐhǎo ma|你好|nǐ hǎo|", "|吗|ma|")]
        [InlineData("我用iPhone", "wǒ yòng|我|wǒ|", "|用|yòng|")]
        [InlineData(" 我 有 3 个 ", "wǒ yǒu gè|我|wǒ|", "|个|gè|")]
        public void PunctuationAndLatinLettersSeparateWords(string query, string start, string contains)
        {
            var result = Get(query);
            Assert.StartsWith(start, result);
            Assert.Contains(contains, result);
        }

        [Theory]
        [InlineData("hello")]
        [InlineData("，。！")]
        [InlineData("こんにちは")]
        [InlineData("日本語のテキスト")]
        [InlineData("привет 你好")]
        public void NoResultForTextThatIsNotChinese(string query)
        {
            Assert.Null(Get(query));
        }
    }
}
