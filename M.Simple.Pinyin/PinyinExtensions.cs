namespace M.Simple.Pinyin
{
    /// <summary>字符串拼音转换的便捷入口。</summary>
    public static class PinyinExtensions
    {
        /// <summary>转换为无声调全拼。自定义词典请创建并复用 PinyinConverter。</summary>
        public static string ToPinyin(this string text, PinyinOptions? options = null)
            => (options == null ? PinyinConverter.Default : new PinyinConverter(options)).ToPinyin(text);

        /// <summary>转换为拼音首字母。非汉字保持原文。</summary>
        public static string ToPinyinInitials(this string text, PinyinOptions? options = null)
            => (options == null ? PinyinConverter.Default : new PinyinConverter(options)).ToInitials(text);
    }
}
