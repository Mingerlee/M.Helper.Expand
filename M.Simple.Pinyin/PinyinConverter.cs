using System;
using System.Collections.Generic;
using System.Text;

namespace M.Simple.Pinyin
{
    /// <summary>离线拼音转换器。构造后可供多个线程复用，词典不会在转换时修改。</summary>
    public sealed class PinyinConverter
    {
        private static readonly IReadOnlyList<string> EmptyReadings = Array.AsReadOnly(new string[0]);
        private readonly string separator;
        private readonly bool uppercase;
        private readonly bool usePhrases;
        private readonly PhraseNode customPhrases = new PhraseNode();

        /// <summary>使用默认选项的共享转换器。</summary>
        public static PinyinConverter Default { get; } = new PinyinConverter();

        /// <summary>内置单字词典收录的 Unicode 码点数。</summary>
        public static int SupportedCharacterCount => PinyinData.Shared.Value.Characters.Count;

        /// <summary>创建转换器，并复制选项及自定义词典。最长词组优先，同长度时自定义词组优先。</summary>
        /// <param name="options">格式及内置词组开关；null 使用默认选项。</param>
        /// <param name="customPhrases">汉字或词组到空格分隔的无声调拼音，例如 重庆 → chong qing。ü 用 v 表示。</param>
        public PinyinConverter(PinyinOptions? options = null, IReadOnlyDictionary<string, string>? customPhrases = null)
        {
            separator = options == null ? "" : options.Separator ?? throw new ArgumentException("Separator cannot be null.", nameof(options));
            uppercase = options?.Uppercase ?? false;
            usePhrases = options?.UsePhraseDictionary ?? true;
            if (customPhrases == null) return;
            foreach (var entry in customPhrases)
                this.customPhrases.Add(entry.Key, ValidatePhrase(entry.Key, entry.Value));
        }

        /// <summary>转换为无声调全拼；ü 输出为 v；未收录字符及非汉字保留原文。</summary>
        /// <exception cref="ArgumentNullException">text 为 null。</exception>
        public string ToPinyin(string text) => Convert(text, false);

        /// <summary>转换为拼音首字母；采用与全拼相同的词组匹配和格式选项。</summary>
        /// <exception cref="ArgumentNullException">text 为 null。</exception>
        public string ToInitials(string text) => Convert(text, true);

        /// <summary>返回单个 UTF-16 字符的所有不同无声调读音。未知字符或单独代理项返回空列表。</summary>
        public IReadOnlyList<string> GetReadings(char character)
            => Readings(character);

        /// <summary>返回单个 Unicode 字符的所有不同无声调读音，包括辅助平面汉字。忽略词组及输出格式选项。</summary>
        /// <exception cref="ArgumentNullException">character 为 null。</exception>
        /// <exception cref="ArgumentException">参数不是一个有效 Unicode 字符。</exception>
        public IReadOnlyList<string> GetReadings(string character)
        {
            if (character == null) throw new ArgumentNullException(nameof(character));
            if (character.Length == 0 || PinyinData.ScalarWidth(character, 0) != character.Length ||
                (character.Length == 1 && char.IsSurrogate(character[0])))
                throw new ArgumentException("Expected exactly one Unicode character.", nameof(character));
            return Readings(PinyinData.CodePoint(character, 0, character.Length));
        }

        private static IReadOnlyList<string> Readings(int codePoint)
            => PinyinData.Shared.Value.Characters.TryGetValue(codePoint, out var values) ? values : EmptyReadings;

        private string Convert(string text, bool initials)
        {
            if (text == null) throw new ArgumentNullException(nameof(text));
            if (text.Length == 0) return "";
            var data = PinyinData.Shared.Value;
            var result = new StringBuilder(text.Length);
            var previousWasPinyin = false;
            for (var index = 0; index < text.Length;)
            {
                var phrase = customPhrases.Match(text, index, out var length);
                if (usePhrases)
                {
                    var builtIn = data.Phrases.Match(text, index, out var builtInLength);
                    if (builtInLength > length) { phrase = builtIn; length = builtInLength; }
                }
                if (phrase != null)
                {
                    foreach (var syllable in phrase) Append(syllable, initials, result, ref previousWasPinyin);
                    index += length;
                    continue;
                }
                var width = PinyinData.ScalarWidth(text, index);
                if (data.Characters.TryGetValue(PinyinData.CodePoint(text, index, width), out var readings))
                    Append(readings[0], initials, result, ref previousWasPinyin);
                else
                {
                    result.Append(text, index, width);
                    previousWasPinyin = false;
                }
                index += width;
            }
            return result.ToString();
        }

        private void Append(string syllable, bool initials, StringBuilder result, ref bool previousWasPinyin)
        {
            if (previousWasPinyin) result.Append(separator);
            var value = initials ? syllable.Substring(0, 1) : syllable;
            result.Append(uppercase ? value.ToUpperInvariant() : value);
            previousWasPinyin = true;
        }

        private static string[] ValidatePhrase(string phrase, string value)
        {
            if (string.IsNullOrEmpty(phrase) || string.IsNullOrWhiteSpace(value))
                throw new ArgumentException("Custom phrases and readings cannot be empty.", "customPhrases");
            var count = 0;
            for (var index = 0; index < phrase.Length;)
            {
                var width = PinyinData.ScalarWidth(phrase, index);
                if (!PinyinData.Shared.Value.Characters.ContainsKey(PinyinData.CodePoint(phrase, index, width)))
                    throw new ArgumentException("Custom phrases must consist of supported Chinese characters: " + phrase, "customPhrases");
                count++;
                index += width;
            }
            var syllables = value.ToLowerInvariant().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (syllables.Length != count)
                throw new ArgumentException("Provide one space-separated syllable per character: " + phrase, "customPhrases");
            foreach (var syllable in syllables)
                foreach (var c in syllable)
                    if (c < 'a' || c > 'z')
                        throw new ArgumentException("Use a-z for custom readings, with v for ü: " + phrase, "customPhrases");
            return syllables;
        }
    }
}
