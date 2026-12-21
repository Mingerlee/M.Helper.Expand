using System.Globalization;
using System.IO.Compression;
using System.Xml;
using System.Xml.Linq;

namespace M.Simple.Excel;

/// <summary>依次写入多个工作表；Dispose 完成 ZIP。调用方保留输出流所有权，不支持并发写入。</summary>
public sealed class ExcelWorkbookWriter : IDisposable
{
    private readonly ZipArchive archive;
    private readonly List<string> sheets = [];
    private readonly List<string> formats = ["General", "yyyy-mm-dd hh:mm:ss"];
    private bool disposed;
    private bool writing;
    private bool faulted;
    internal void Abort() => faulted = true;

    public ExcelWorkbookWriter(Stream output)
    {
        ArgumentNullException.ThrowIfNull(output);
        if (!output.CanWrite) throw new ArgumentException("输出流不可写。", nameof(output));
        archive = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true);
    }

    public Task WriteSheetAsync<T>(IEnumerable<T> rows, Action<ExcelOptions<T>>? configure = null, CancellationToken cancellationToken = default) where T : class
        => WriteSheetAsync(Excel.AsAsync(rows, cancellationToken), configure, cancellationToken);

    public async Task WriteSheetAsync<T>(IAsyncEnumerable<T> rows, Action<ExcelOptions<T>>? configure = null, CancellationToken cancellationToken = default) where T : class
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        ArgumentNullException.ThrowIfNull(rows);
        if (writing || faulted) throw new InvalidOperationException("工作簿正在写入或之前写入已失败。 ");
        var options = new ExcelOptions<T>(); configure?.Invoke(options);
        var columns = options.GetColumns(false);
        ValidateName(options.SheetName);
        var styles = columns.Select(c => Style(c.NumberFormat ?? (IsDate(c.Property.PropertyType) ? formats[1] : "General"))).ToArray();
        writing = true;
        XmlWriter? xml = null;
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            var part = 1;
            var rowIndex = options.HeaderRow;
            xml = StartSheet(options.SheetName, columns, options);
            await foreach (var row in rows.WithCancellation(cancellationToken).ConfigureAwait(false))
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (row is null) throw new ArgumentException("导出数据不能包含 null 行。", nameof(rows));
                if (rowIndex == options.MaxRowsPerSheet)
                {
                    EndSheet(xml, columns.Count, rowIndex, options); xml.Dispose(); xml = null;
                    var suffix = "_" + ++part;
                    var name = options.SheetName[..Math.Min(options.SheetName.Length, 31 - suffix.Length)] + suffix;
                    xml = StartSheet(name, columns, options); rowIndex = options.HeaderRow;
                }
                rowIndex++;
                xml.WriteStartElement("row", XmlPackage.Main); xml.WriteAttributeString("r", rowIndex.ToString(CultureInfo.InvariantCulture));
                for (var i = 0; i < columns.Count; i++)
                    Cell(xml, XmlPackage.ColumnName(i) + rowIndex, columns[i].Property.GetValue(row), styles[i], columns[i].Text);
                xml.WriteEndElement();
            }
            EndSheet(xml, columns.Count, rowIndex, options);
        }
        catch { faulted = true; throw; }
        finally { xml?.Dispose(); writing = false; }
    }

    private XmlWriter StartSheet<T>(string name, IReadOnlyList<ExcelColumn<T>> columns, ExcelOptions<T> options) where T : class
    {
        ValidateName(name); sheets.Add(name);
        var xml = XmlPackage.Writer(archive, $"xl/worksheets/sheet{sheets.Count}.xml");
        xml.WriteStartElement("worksheet", XmlPackage.Main);
        if (options.FreezeHeader)
        {
            xml.WriteStartElement("sheetViews"); xml.WriteStartElement("sheetView"); xml.WriteAttributeString("workbookViewId", "0");
            xml.WriteStartElement("pane"); xml.WriteAttributeString("ySplit", options.HeaderRow.ToString(CultureInfo.InvariantCulture));
            xml.WriteAttributeString("topLeftCell", "A" + (options.HeaderRow + 1)); xml.WriteAttributeString("activePane", "bottomLeft"); xml.WriteAttributeString("state", "frozen");
            xml.WriteEndElement(); xml.WriteEndElement(); xml.WriteEndElement();
        }
        xml.WriteStartElement("cols");
        for (var i = 0; i < columns.Count; i++)
        {
            xml.WriteStartElement("col"); xml.WriteAttributeString("min", (i + 1).ToString(CultureInfo.InvariantCulture)); xml.WriteAttributeString("max", (i + 1).ToString(CultureInfo.InvariantCulture));
            xml.WriteAttributeString("width", columns[i].ColumnWidth.ToString(CultureInfo.InvariantCulture)); xml.WriteAttributeString("customWidth", "1"); xml.WriteEndElement();
        }
        xml.WriteEndElement(); xml.WriteStartElement("sheetData");
        xml.WriteStartElement("row"); xml.WriteAttributeString("r", options.HeaderRow.ToString(CultureInfo.InvariantCulture));
        for (var i = 0; i < columns.Count; i++) Cell(xml, XmlPackage.ColumnName(i) + options.HeaderRow, columns[i].Name, 0, true);
        xml.WriteEndElement();
        return xml;
    }

    private static void EndSheet<T>(XmlWriter xml, int columns, int lastRow, ExcelOptions<T> options) where T : class
    {
        xml.WriteEndElement();
        if (options.AutoFilter)
        {
            xml.WriteStartElement("autoFilter"); xml.WriteAttributeString("ref", $"A{options.HeaderRow}:{XmlPackage.ColumnName(columns - 1)}{lastRow}"); xml.WriteEndElement();
        }
        xml.WriteEndElement();
    }

    private static void Cell(XmlWriter xml, string address, object? value, int style, bool text)
    {
        if (value is null) return;
        xml.WriteStartElement("c", XmlPackage.Main); xml.WriteAttributeString("r", address);
        if (style != 0 && !text) xml.WriteAttributeString("s", style.ToString(CultureInfo.InvariantCulture));
        string? number = null;
        if (!text)
        {
            number = value switch
            {
                DateTime dt => DateSerial(dt),
                DateOnly date => DateSerial(date.ToDateTime(TimeOnly.MinValue)),
                byte or sbyte or short or ushort or int or uint or long or ulong or decimal => Convert.ToString(value, CultureInfo.InvariantCulture),
                double d when double.IsFinite(d) => d.ToString("R", CultureInfo.InvariantCulture),
                float f when float.IsFinite(f) => f.ToString("R", CultureInfo.InvariantCulture),
                _ => null
            };
        }
        if (!text && value is bool b)
        { xml.WriteAttributeString("t", "b"); xml.WriteElementString("v", b ? "1" : "0"); }
        else if (number is not null) xml.WriteElementString("v", number);
        else
        {
            var content = Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";
            if (content.Length > 32767) throw new ArgumentException($"单元格 {address} 超过 32767 个字符。 ");
            xml.WriteAttributeString("t", "inlineStr"); xml.WriteStartElement("is"); xml.WriteStartElement("t");
            xml.WriteAttributeString("xml", "space", "http://www.w3.org/XML/1998/namespace", "preserve"); xml.WriteString(XmlPackage.EncodeText(content));
            xml.WriteEndElement(); xml.WriteEndElement();
        }
        xml.WriteEndElement();
    }

    private static string DateSerial(DateTime date)
    {
        if (date < new DateTime(1900, 1, 1)) throw new ArgumentOutOfRangeException(nameof(date), "日期不能早于 1900-01-01。 ");
        var serial = date.ToOADate();
        if (date < new DateTime(1900, 3, 1)) serial--;
        return serial.ToString("R", CultureInfo.InvariantCulture);
    }
    private static bool IsDate(Type type) { type = Nullable.GetUnderlyingType(type) ?? type; return type == typeof(DateTime) || type == typeof(DateOnly); }
    private int Style(string format)
    {
        var index = formats.IndexOf(format);
        if (index >= 0) return index;
        if (formats.Count >= 64000) throw new InvalidOperationException("样式数量超出限制。 ");
        formats.Add(format); return formats.Count - 1;
    }
    private void ValidateName(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 31 || name.IndexOfAny(['[', ']', ':', '*', '?', '/', '\\']) >= 0 || name.StartsWith('\'') || name.EndsWith('\''))
            throw new ArgumentException("工作表名称无效。", nameof(name));
        if (sheets.Contains(name, StringComparer.OrdinalIgnoreCase)) throw new ArgumentException("工作表名称重复。", nameof(name));
    }

    public void Dispose()
    {
        if (disposed) return;
        if (writing) throw new InvalidOperationException("写入完成后才能释放工作簿。 ");
        disposed = true;
        try
        {
            if (faulted) return;
            if (sheets.Count == 0) throw new InvalidOperationException("工作簿至少需要一个工作表。 ");
            XNamespace ns = XmlPackage.Main, rel = XmlPackage.PackageRel, types = "http://schemas.openxmlformats.org/package/2006/content-types";
            XmlPackage.Document(archive, "[Content_Types].xml", new XElement(types + "Types",
                new XElement(types + "Default", new XAttribute("Extension", "rels"), new XAttribute("ContentType", "application/vnd.openxmlformats-package.relationships+xml")),
                new XElement(types + "Default", new XAttribute("Extension", "xml"), new XAttribute("ContentType", "application/xml")),
                Override("/xl/workbook.xml", "sheet.main"), Override("/xl/styles.xml", "styles"),
                sheets.Select((_, i) => Override($"/xl/worksheets/sheet{i + 1}.xml", "worksheet"))));
            XElement Override(string path, string kind) => new(types + "Override", new XAttribute("PartName", path), new XAttribute("ContentType", $"application/vnd.openxmlformats-officedocument.spreadsheetml.{kind}+xml"));
            XElement Relationship(string id, string kind, string target) => new(rel + "Relationship", new XAttribute("Id", id), new XAttribute("Type", XmlPackage.Rel + "/" + kind), new XAttribute("Target", target));
            XmlPackage.Document(archive, "_rels/.rels", new XElement(rel + "Relationships", Relationship("rId1", "officeDocument", "xl/workbook.xml")));
            XmlPackage.Document(archive, "xl/workbook.xml", new XElement(ns + "workbook", new XAttribute(XNamespace.Xmlns + "r", XmlPackage.Rel),
                new XElement(ns + "sheets", sheets.Select((name, i) => new XElement(ns + "sheet", new XAttribute("name", name), new XAttribute("sheetId", i + 1), new XAttribute(XName.Get("id", XmlPackage.Rel), "rId" + (i + 1)))))));
            XmlPackage.Document(archive, "xl/_rels/workbook.xml.rels", new XElement(rel + "Relationships",
                sheets.Select((_, i) => Relationship("rId" + (i + 1), "worksheet", $"worksheets/sheet{i + 1}.xml")), Relationship("styles", "styles", "styles.xml")));
            XmlPackage.Document(archive, "xl/styles.xml", new XElement(ns + "styleSheet",
                new XElement(ns + "numFmts", new XAttribute("count", formats.Count - 1), formats.Skip(1).Select((f, i) => new XElement(ns + "numFmt", new XAttribute("numFmtId", 164 + i), new XAttribute("formatCode", f)))),
                new XElement(ns + "fonts", new XAttribute("count", 1), new XElement(ns + "font", new XElement(ns + "sz", new XAttribute("val", 11)), new XElement(ns + "name", new XAttribute("val", "Calibri")))),
                new XElement(ns + "fills", new XAttribute("count", 2), new XElement(ns + "fill", new XElement(ns + "patternFill", new XAttribute("patternType", "none"))), new XElement(ns + "fill", new XElement(ns + "patternFill", new XAttribute("patternType", "gray125")))),
                new XElement(ns + "borders", new XAttribute("count", 1), new XElement(ns + "border")),
                new XElement(ns + "cellStyleXfs", new XAttribute("count", 1), new XElement(ns + "xf", new XAttribute("numFmtId", 0), new XAttribute("fontId", 0), new XAttribute("fillId", 0), new XAttribute("borderId", 0))),
                new XElement(ns + "cellXfs", new XAttribute("count", formats.Count), formats.Select((_, i) => new XElement(ns + "xf", new XAttribute("numFmtId", i == 0 ? 0 : 163 + i), new XAttribute("fontId", 0), new XAttribute("fillId", 0), new XAttribute("borderId", 0), new XAttribute("xfId", 0), new XAttribute("applyNumberFormat", i == 0 ? 0 : 1)))),
                new XElement(ns + "cellStyles", new XAttribute("count", 1), new XElement(ns + "cellStyle", new XAttribute("name", "Normal"), new XAttribute("xfId", 0), new XAttribute("builtinId", 0)))));
        }
        finally { archive.Dispose(); }
    }
}
