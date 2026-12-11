using System.Collections;
using System.Globalization;
using M.Simple.Pinyin;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace M.Simple.Pinyin.Test;

[TestClass]
public sealed class PinyinTests
{
    [DataTestMethod]
    [DataRow("中国", "zhongguo", "zg")]
    [DataRow("重庆银行", "chongqingyinhang", "cqyh")]
    [DataRow("重庆市长大了", "chongqingshizhangdale", "cqszdl")]
    [DataRow("音乐快乐", "yinyuekuaile", "yykl")]
    [DataRow("長江銀行", "changjiangyinhang", "cjyh")]
    [DataRow("厦门六安蚌埠", "xiamenluanbengbu", "xmlabb")]
    [DataRow("女绿略", "nvlvlve", "nll")]
    [DataRow("𠮷", "ji", "j")]
    [DataRow("〇", "ling", "l")]
    [DataRow("A1-中国🙂𐀀", "A1-zhongguo🙂𐀀", "A1-zg🙂𐀀")]
    [DataRow("Hello 123!", "Hello 123!", "Hello 123!")]
    [DataRow("", "", "")]
    [DataRow(" \t\r\n", " \t\r\n", " \t\r\n")]
    public void ConvertsPinyinAndInitials(string text, string pinyin, string initials)
    {
        Assert.AreEqual(pinyin, text.ToPinyin());
        Assert.AreEqual(initials, text.ToPinyinInitials());
    }

    [TestMethod]
    public void FormatsOnlyConvertedSyllablesAndPreservesNonChineseBoundaries()
    {
        var converter = new PinyinConverter(new PinyinOptions { Separator = "-", Uppercase = true });
        Assert.AreEqual("CHONG-QINGabcZHONG!🙂ZHONG-GUO", converter.ToPinyin("重庆abc中!🙂中国"));
        Assert.AreEqual("C-QabcZ!🙂Z-G", converter.ToInitials("重庆abc中!🙂中国"));
    }

    [TestMethod]
    public void ReturnsDistinctImmutableReadingsRatherThanPhraseGuesses()
    {
        var readings = PinyinConverter.Default.GetReadings('重');
        CollectionAssert.Contains(readings.ToArray(), "zhong");
        CollectionAssert.Contains(readings.ToArray(), "chong");
        Assert.AreEqual(readings.Count, readings.Distinct().Count());
        Assert.AreEqual(0, PinyinConverter.Default.GetReadings('A').Count);
        Assert.AreEqual(0, PinyinConverter.Default.GetReadings('\uD800').Count);
        CollectionAssert.AreEqual(new[] { "ji" }, PinyinConverter.Default.GetReadings("𠮷").ToArray());
        Assert.ThrowsException<NotSupportedException>(() => ((IList)readings)[0] = "broken");
        Assert.ThrowsException<ArgumentNullException>(() => PinyinConverter.Default.GetReadings((string)null!));
        foreach (var invalid in new[] { "", "中国", "\uD800", "\uDC00", "🙂中" })
            Assert.ThrowsException<ArgumentException>(() => PinyinConverter.Default.GetReadings(invalid));
    }

    [TestMethod]
    public void CustomPhrasesUseLongestMatchAndDoNotChangeSharedData()
    {
        var converter = new PinyinConverter(customPhrases: new Dictionary<string, string>
        {
            ["重庆"] = "zhong qing",
            ["重庆市"] = "chong qing shi",
            ["单田芳"] = "shan tian fang"
        });
        Assert.AreEqual("zhongqing", converter.ToPinyin("重庆"));
        Assert.AreEqual("chongqingshi", converter.ToPinyin("重庆市"));
        Assert.AreEqual("shantianfang", converter.ToPinyin("单田芳"));
        Assert.AreEqual("stf", converter.ToInitials("单田芳"));
        Assert.AreEqual("chongqing", "重庆".ToPinyin());
        Assert.AreEqual("zhong", converter.GetReadings('重')[0]);
    }

    [TestMethod]
    public void BuiltInAndCustomPhrasesFollowTheDocumentedLongestMatchRule()
    {
        var converter = new PinyinConverter(customPhrases: new Dictionary<string, string> { ["重"] = "chong" });
        Assert.AreEqual("zhongliang", converter.ToPinyin("重量"));
        var disabled = new PinyinConverter(new PinyinOptions { UsePhraseDictionary = false },
            new Dictionary<string, string> { ["重"] = "chong" });
        Assert.AreEqual("chongliang", disabled.ToPinyin("重量"));
        Assert.AreEqual("zhongqing", new PinyinConverter(new PinyinOptions { UsePhraseDictionary = false }).ToPinyin("重庆"));
    }

    [TestMethod]
    public void CopiesMutableCallerSettingsAndDictionary()
    {
        var options = new PinyinOptions { Separator = ":", Uppercase = true };
        var phrases = new Dictionary<string, string> { ["单田芳"] = "shan tian fang" };
        var converter = new PinyinConverter(options, phrases);
        options.Separator = "!";
        options.Uppercase = false;
        phrases["单田芳"] = "dan tian fang";
        phrases.Clear();
        Assert.AreEqual("SHAN:TIAN:FANG", converter.ToPinyin("单田芳"));
    }

    [TestMethod]
    public void ValidatesInvalidCustomDictionaryEntriesAndOptions()
    {
        Assert.ThrowsException<ArgumentException>(() => new PinyinConverter(new PinyinOptions { Separator = null! }));
        foreach (var pair in new[]
        {
            ("", "zhong"), ("重", ""), ("中国", "zhong"), ("重", "zhong guo"),
            ("重", "zhòng"), ("重", "zhong4"), ("女", "nü"), ("A", "a"), ("\uD800", "a")
        })
            Assert.ThrowsException<ArgumentException>(() => new PinyinConverter(customPhrases:
                new Dictionary<string, string> { [pair.Item1] = pair.Item2 }));
        var converter = new PinyinConverter(customPhrases: new Dictionary<string, string> { ["女"] = "NV" });
        Assert.AreEqual("nv", converter.ToPinyin("女"));
    }

    [TestMethod]
    public void HandlesNullAndUnpairedSurrogatesWithoutLosingOriginalText()
    {
        Assert.ThrowsException<ArgumentNullException>(() => PinyinConverter.Default.ToPinyin(null!));
        Assert.ThrowsException<ArgumentNullException>(() => PinyinConverter.Default.ToInitials(null!));
        const string input = "\uD800中\uDC00";
        Assert.AreEqual("\uD800zhong\uDC00", input.ToPinyin());
    }

    [TestMethod]
    public void HandlesLargeInputsAndConcurrentReuseWithInvariantOutput()
    {
        var converter = new PinyinConverter(new PinyinOptions { Uppercase = true });
        Parallel.For(0, 100, _ =>
        {
            var previous = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("tr-TR");
                Assert.AreEqual("YINHANG🙂CHONGQING", converter.ToPinyin("银行🙂重庆"));
            }
            finally { CultureInfo.CurrentCulture = previous; }
        });
        Assert.AreEqual(string.Concat(Enumerable.Repeat("chongqingyinhang", 10000)),
            string.Concat(Enumerable.Repeat("重庆银行", 10000)).ToPinyin());
    }

    [TestMethod]
    public void EmbeddedCharacterDictionaryIsCompleteAndWellFormed()
    {
        using var reader = new StreamReader(typeof(PinyinConverter).Assembly.GetManifestResourceStream("M.Simple.Pinyin.characters.tsv")!);
        var count = 0;
        var hasSupplementary = false;
        string? line;
        while ((line = reader.ReadLine()) != null)
        {
            if (line.StartsWith('#') || line.Length == 0) continue;
            var fields = line.Split('\t');
            var codePoint = int.Parse(fields[0], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            var character = char.ConvertFromUtf32(codePoint);
            hasSupplementary |= character.Length == 2;
            var readings = PinyinConverter.Default.GetReadings(character);
            Assert.IsTrue(readings.Count > 0, fields[0]);
            Assert.AreEqual(readings.Count, readings.Distinct().Count(), fields[0]);
            foreach (var reading in readings)
                Assert.IsTrue(reading.Length > 0 && reading.All(c => c >= 'a' && c <= 'z'), fields[0]);
            Assert.AreEqual(readings[0], PinyinConverter.Default.ToPinyin(character), fields[0]);
            count++;
        }
        Assert.IsTrue(hasSupplementary);
        Assert.IsTrue(count > 40000, $"Unexpected dictionary size: {count}");
        Assert.AreEqual(count, PinyinConverter.SupportedCharacterCount);
    }

    [TestMethod]
    public void EveryBuiltInPhraseHasOneValidReadingPerCharacter()
    {
        using var reader = new StreamReader(typeof(PinyinConverter).Assembly.GetManifestResourceStream("M.Simple.Pinyin.phrases.tsv")!);
        var seen = new HashSet<string>();
        string? line;
        while ((line = reader.ReadLine()) != null)
        {
            if (line.StartsWith('#') || line.Length == 0) continue;
            var fields = line.Split('\t');
            Assert.IsTrue(seen.Add(fields[0]), "Duplicate phrase: " + fields[0]);
            var syllables = fields[1].Split(' ');
            var offset = 0;
            var syllableIndex = 0;
            while (offset < fields[0].Length)
            {
                var width = char.IsHighSurrogate(fields[0][offset]) ? 2 : 1;
                var readings = PinyinConverter.Default.GetReadings(fields[0].Substring(offset, width));
                CollectionAssert.Contains(readings.ToArray(), syllables[syllableIndex], fields[0]);
                offset += width;
                syllableIndex++;
            }
            Assert.AreEqual(syllables.Length, syllableIndex, fields[0]);
            Assert.AreEqual(string.Concat(syllables), fields[0].ToPinyin(), fields[0]);
        }
        Assert.IsTrue(seen.Count > 100);
    }
}
