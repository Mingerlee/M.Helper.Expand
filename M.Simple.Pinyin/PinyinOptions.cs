namespace M.Simple.Pinyin
{
    /// <summary>转换格式。转换器在构造时复制这些选项。</summary>
    public sealed class PinyinOptions
    {
        /// <summary>相邻拼音音节之间的分隔符，默认空字符串。原文中的非汉字边界不添加分隔符。</summary>
        public string Separator { get; set; } = "";

        /// <summary>是否将转换得到的拼音改为大写。原文中的英文保持不变。</summary>
        public bool Uppercase { get; set; }

        /// <summary>是否启用内置常见词组。自定义词典始终生效。</summary>
        public bool UsePhraseDictionary { get; set; } = true;
    }
}
