using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace M.Simple.Pinyin
{
    internal sealed class PhraseNode
    {
        internal readonly Dictionary<char, PhraseNode> Children = new Dictionary<char, PhraseNode>();
        internal string[]? Syllables;

        internal void Add(string phrase, string[] syllables)
        {
            var node = this;
            foreach (var c in phrase)
            {
                if (!node.Children.TryGetValue(c, out var next))
                    node.Children.Add(c, next = new PhraseNode());
                node = next;
            }
            node.Syllables = syllables;
        }

        internal string[]? Match(string text, int start, out int length)
        {
            var node = this;
            string[]? match = null;
            length = 0;
            for (var i = start; i < text.Length && node.Children.TryGetValue(text[i], out var next); i++)
            {
                node = next;
                if (node.Syllables == null) continue;
                match = node.Syllables;
                length = i - start + 1;
            }
            return match;
        }
    }

    internal sealed class PinyinData
    {
        internal static readonly Lazy<PinyinData> Shared = new Lazy<PinyinData>(() => new PinyinData());
        internal readonly Dictionary<int, IReadOnlyList<string>> Characters = new Dictionary<int, IReadOnlyList<string>>();
        internal readonly PhraseNode Phrases = new PhraseNode();

        private PinyinData()
        {
            using (var reader = Open("characters.tsv"))
            {
                string? line;
                while ((line = reader.ReadLine()) != null)
                {
                    if (line.Length == 0 || line[0] == '#') continue;
                    var fields = line.Split('\t');
                    var codePoint = int.Parse(fields[0], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                    Characters.Add(codePoint, Array.AsReadOnly(fields[1].Split(',')));
                }
            }
            using (var reader = Open("phrases.tsv"))
            {
                string? line;
                while ((line = reader.ReadLine()) != null)
                {
                    if (line.Length == 0 || line[0] == '#') continue;
                    var fields = line.Split('\t');
                    Phrases.Add(fields[0], fields[1].Split(' '));
                }
            }
        }

        private static StreamReader Open(string name)
        {
            var stream = typeof(PinyinData).Assembly.GetManifestResourceStream("M.Simple.Pinyin." + name);
            if (stream == null) throw new InvalidOperationException("Missing embedded pinyin dictionary: " + name);
            return new StreamReader(stream);
        }

        internal static int ScalarWidth(string value, int index)
            => char.IsHighSurrogate(value[index]) && index + 1 < value.Length && char.IsLowSurrogate(value[index + 1]) ? 2 : 1;

        internal static int CodePoint(string value, int index, int width)
            => width == 2 ? char.ConvertToUtf32(value[index], value[index + 1]) : value[index];
    }
}
