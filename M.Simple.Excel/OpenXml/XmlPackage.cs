using System.IO.Compression;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using System.Globalization;
using System.Text.RegularExpressions;

namespace M.Simple.Excel;

internal static class XmlPackage
{
    internal const string Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    internal const string Rel = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    internal const string PackageRel = "http://schemas.openxmlformats.org/package/2006/relationships";
    internal static readonly XNamespace Ns = Main;
    private static readonly Regex EscapedText = new("_x([0-9a-fA-F]{4})_", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
    internal static string DecodeText(string text) => EscapedText.Replace(text, m => ((char)int.Parse(m.Groups[1].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture)).ToString());
    internal static string EncodeText(string text)
    {
        var escaped = EscapedText.Replace(text, m => "_x005F_" + m.Value[1..]);
        var result = new StringBuilder(escaped.Length);
        foreach (var character in escaped)
        {
            if (character == '\r' || character < 32 && character is not '\t' and not '\n')
                result.Append("_x").Append(((int)character).ToString("X4", CultureInfo.InvariantCulture)).Append('_');
            else result.Append(character);
        }
        return result.ToString();
    }
    internal static XmlReader Reader(ZipArchiveEntry entry, long maxCharacters) => XmlReader.Create(entry.Open(), new XmlReaderSettings
    {
        DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, CloseInput = true,
        MaxCharactersInDocument = maxCharacters, IgnoreComments = true, IgnoreWhitespace = true
    });
    internal static XDocument Document(ZipArchiveEntry entry)
    {
        using var reader = Reader(entry, 4 * 1024 * 1024);
        return XDocument.Load(reader);
    }
    internal static XmlWriter Writer(ZipArchive zip, string path) => XmlWriter.Create(zip.CreateEntry(path, CompressionLevel.Fastest).Open(),
        new XmlWriterSettings { Encoding = new UTF8Encoding(false), CloseOutput = true, CheckCharacters = true });
    internal static void Document(ZipArchive zip, string path, XElement root)
    {
        using var writer = Writer(zip, path);
        root.Save(writer);
    }
    internal static string ColumnName(int index)
    {
        var result = "";
        for (index++; index > 0; index = (index - 1) / 26) result = (char)('A' + (index - 1) % 26) + result;
        return result;
    }
    internal static string Resolve(string source, string target)
    {
        if (string.IsNullOrWhiteSpace(target) || target.Contains('\\')) throw new InvalidDataException("无效的工作簿关系路径。 ");
        var root = new Uri("https://xlsx.invalid/");
        var uri = new Uri(new Uri(root, source), target);
        if (uri.Host != root.Host || uri.Scheme != root.Scheme || uri.Query.Length != 0 || uri.Fragment.Length != 0)
            throw new InvalidDataException("不支持外部工作簿关系。 ");
        return Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/'));
    }
}
