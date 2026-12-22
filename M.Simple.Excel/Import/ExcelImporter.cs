using System.Globalization;
using System.IO.Compression;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace M.Simple.Excel;

internal static class ExcelImporter
{
    private sealed record Cell(string? Value, string? Type, int Style, bool Formula);

    internal static async IAsyncEnumerable<ExcelRowResult<T>> Read<T>(Stream input, Action<ExcelOptions<T>>? configure,
        [EnumeratorCancellation] CancellationToken cancellationToken) where T : class, new()
    {
        ArgumentNullException.ThrowIfNull(input);
        if (!input.CanRead) throw new ArgumentException("输入流不可读。", nameof(input));
        var options = new ExcelOptions<T>(); configure?.Invoke(options);
        var columns = options.GetColumns(true);
        var limits = options.Limits;
        FileStream? temporary = null;
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            Stream source = input;
            if (!input.CanSeek)
            {
                var path = Path.Combine(Path.GetTempPath(), "m-simple-excel-" + Guid.NewGuid().ToString("N") + ".tmp");
                temporary = new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 81920,
                    FileOptions.Asynchronous | FileOptions.DeleteOnClose);
                var buffer = new byte[81920]; long total = 0; int count;
                while ((count = await input.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
                {
                    total += count;
                    if (total > limits.MaxInputBytes) throw new InvalidDataException("输入文件超出大小限制。 ");
                    await temporary.WriteAsync(buffer.AsMemory(0, count), cancellationToken).ConfigureAwait(false);
                }
                temporary.Position = 0; source = temporary;
            }
            else if (input.Length > limits.MaxInputBytes) throw new InvalidDataException("输入文件超出大小限制。 ");

            using var archive = new ZipArchive(source, ZipArchiveMode.Read, leaveOpen: true);
            if (archive.Entries.Count > limits.MaxEntries) throw new InvalidDataException("ZIP 条目数超出限制。 ");
            long unpacked = 0;
            var entries = new Dictionary<string, ZipArchiveEntry>(StringComparer.Ordinal);
            foreach (var entry in archive.Entries)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (entry.Length > limits.MaxUncompressedBytes - unpacked) throw new InvalidDataException("解压大小超出限制。 ");
                unpacked += entry.Length;
                if (!entries.TryAdd(entry.FullName, entry)) throw new InvalidDataException("ZIP 内存在重复条目。 ");
            }
            ZipArchiveEntry Entry(string path) => entries.TryGetValue(path, out var value) ? value : throw new InvalidDataException($"缺少文件：{path}");
            var rootRels = XmlPackage.Document(Entry("_rels/.rels"));
            var office = Relationships(rootRels).SingleOrDefault(x => ((string?)x.Attribute("Type"))?.EndsWith("/officeDocument", StringComparison.Ordinal) == true)
                ?? throw new InvalidDataException("找不到工作簿关系。 ");
            var workbookPath = Target("", office);
            var workbook = XmlPackage.Document(Entry(workbookPath));
            if (workbook.Root?.Name != XmlPackage.Ns + "workbook") throw new InvalidDataException("只支持标准 .xlsx 工作簿。 ");
            var slash = workbookPath.LastIndexOf('/');
            var relationPath = (slash >= 0 ? workbookPath[..(slash + 1)] : "") + "_rels/" + workbookPath[(slash + 1)..] + ".rels";
            var rels = Relationships(XmlPackage.Document(Entry(relationPath))).ToDictionary(x => (string)x.Attribute("Id")!, StringComparer.Ordinal);
            var sheet = workbook.Root.Element(XmlPackage.Ns + "sheets")?.Elements(XmlPackage.Ns + "sheet")
                .FirstOrDefault(x => string.Equals((string?)x.Attribute("name"), options.SheetName, StringComparison.OrdinalIgnoreCase))
                ?? throw new InvalidDataException($"找不到工作表：{options.SheetName}");
            var id = (string?)sheet.Attribute(XName.Get("id", XmlPackage.Rel));
            if (id is null || !rels.TryGetValue(id, out var sheetRelation) || !((string?)sheetRelation.Attribute("Type") ?? "").EndsWith("/worksheet", StringComparison.Ordinal))
                throw new InvalidDataException("无效的工作表关系。 ");
            var shared = new List<string>();
            var sharedRelation = rels.Values.SingleOrDefault(x => ((string?)x.Attribute("Type"))?.EndsWith("/sharedStrings", StringComparison.Ordinal) == true);
            if (sharedRelation is not null)
            {
                using var reader = XmlPackage.Reader(Entry(Target(workbookPath, sharedRelation)), limits.MaxUncompressedBytes);
                long chars = 0;
                while (reader.Read())
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (reader.NodeType != XmlNodeType.Element || reader.LocalName != "si" || reader.NamespaceURI != XmlPackage.Main) continue;
                    using var subtree = reader.ReadSubtree();
                    var value = XmlPackage.DecodeText(Text(subtree, checked(limits.MaxCellLength * 7)));
                    if (value.Length > limits.MaxCellLength) throw new InvalidDataException("单元格文本超出长度限制。 ");
                    chars += value.Length;
                    if (chars > limits.MaxSharedStringCharacters || shared.Count >= limits.MaxSharedStrings) throw new InvalidDataException("共享字符串表超出限制。 ");
                    shared.Add(value);
                }
            }
            var dateStyles = new HashSet<int>();
            var stylesRelation = rels.Values.SingleOrDefault(x => ((string?)x.Attribute("Type"))?.EndsWith("/styles", StringComparison.Ordinal) == true);
            if (stylesRelation is not null)
            {
                var styles = XmlPackage.Document(Entry(Target(workbookPath, stylesRelation)));
                var formats = styles.Root?.Element(XmlPackage.Ns + "numFmts")?.Elements(XmlPackage.Ns + "numFmt")
                    .ToDictionary(x => (int)x.Attribute("numFmtId")!, x => (string?)x.Attribute("formatCode") ?? "") ?? [];
                var index = 0;
                foreach (var xf in styles.Root?.Element(XmlPackage.Ns + "cellXfs")?.Elements(XmlPackage.Ns + "xf") ?? [])
                {
                    var number = (int?)xf.Attribute("numFmtId") ?? 0;
                    if (number is >= 14 and <= 22 or >= 27 and <= 36 or >= 45 and <= 47 or >= 50 and <= 58 ||
                        formats.TryGetValue(number, out var format) && IsDateFormat(format)) dateStyles.Add(index);
                    index++;
                }
            }
            var date1904 = (string?)workbook.Root.Element(XmlPackage.Ns + "workbookPr")?.Attribute("date1904") is "1" or "true";
            using var worksheet = XmlPackage.Reader(Entry(Target(workbookPath, sheetRelation)), limits.MaxUncompressedBytes);
            Dictionary<string, int>? headers = null;
            var previousRow = 0;
            while (worksheet.Read())
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (worksheet.NodeType != XmlNodeType.Element || worksheet.LocalName != "row" || worksheet.NamespaceURI != XmlPackage.Main) continue;
                var rowNumber = worksheet.GetAttribute("r") is { } r ? int.Parse(r, CultureInfo.InvariantCulture) : previousRow + 1;
                if (rowNumber <= previousRow || rowNumber > limits.MaxRows) throw new InvalidDataException("行号无效或超出限制。 ");
                previousRow = rowNumber;
                var cells = new Dictionary<int, Cell>();
                using (var rowReader = worksheet.ReadSubtree())
                {
                    var lastColumn = -1;
                    while (rowReader.Read())
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        if (rowReader.NodeType != XmlNodeType.Element || rowReader.LocalName != "c" || rowReader.NamespaceURI != XmlPackage.Main) continue;
                        var address = rowReader.GetAttribute("r");
                        var column = address is null ? lastColumn + 1 : ColumnIndex(address, rowNumber);
                        if (column <= lastColumn || column >= limits.MaxColumns) throw new InvalidDataException("列地址无效或超出限制。 ");
                        lastColumn = column;
                        var type = rowReader.GetAttribute("t");
                        var style = rowReader.GetAttribute("s") is { } s ? int.Parse(s, CultureInfo.InvariantCulture) : 0;
                        using var cellReader = rowReader.ReadSubtree();
                        string? value = null; var formula = false;
                        while (cellReader.Read())
                        {
                            if (cellReader.NodeType != XmlNodeType.Element || cellReader.NamespaceURI != XmlPackage.Main) continue;
                            if (cellReader.LocalName == "f")
                            {
                                formula = true;
                                using var part = cellReader.ReadSubtree();
                                var f = Text(part, limits.MaxCellLength, allText: true);
                                if (options.FormulaMode == ExcelFormulaMode.FormulaText) value = "=" + f;
                            }
                            else if (cellReader.LocalName == "v")
                            {
                                using var part = cellReader.ReadSubtree();
                                var v = Text(part, limits.MaxCellLength, allText: true);
                                if (!formula || options.FormulaMode != ExcelFormulaMode.FormulaText) value = v;
                            }
                            else if (cellReader.LocalName == "is")
                            {
                                using var part = cellReader.ReadSubtree();
                                value = XmlPackage.DecodeText(Text(part, checked(limits.MaxCellLength * 7)));
                                if (value.Length > limits.MaxCellLength) throw new InvalidDataException("单元格文本超出长度限制。 ");
                            }
                        }
                        if (type == "s" && !(formula && options.FormulaMode == ExcelFormulaMode.FormulaText))
                        {
                            if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var sharedIndex) || sharedIndex < 0 || sharedIndex >= shared.Count)
                                throw new InvalidDataException("共享字符串索引无效。 ");
                            value = shared[sharedIndex];
                        }
                        cells.Add(column, new Cell(value, type, style, formula));
                    }
                }
                if (rowNumber < options.HeaderRow) continue;
                if (rowNumber == options.HeaderRow)
                {
                    headers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                    foreach (var pair in cells)
                    {
                        var title = pair.Value.Value?.Trim();
                        if (!string.IsNullOrEmpty(title) && !headers.TryAdd(title, pair.Key)) throw new InvalidDataException($"表头重复：{title}");
                    }
                    var missing = columns.Where(c => !headers.ContainsKey(c.Name)).Select(c => c.Name).ToArray();
                    if (missing.Length > 0) throw new InvalidDataException("缺少映射列：" + string.Join("、", missing));
                    continue;
                }
                if (headers is null) throw new InvalidDataException("找不到表头行。 ");
                if (cells.Values.All(c => string.IsNullOrEmpty(c.Value) && !c.Formula)) continue;
                var entity = new T(); var errors = new List<ExcelImportError>();
                foreach (var column in columns)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    cells.TryGetValue(headers[column.Name], out var cell);
                    try
                    {
                        if (cell?.Type == "e") throw new FormatException("单元格包含 Excel 错误。 ");
                        if (cell?.Formula == true && options.FormulaMode == ExcelFormulaMode.Reject) throw new FormatException("不允许公式。 ");
                        if (cell?.Formula == true && options.FormulaMode == ExcelFormulaMode.CachedValue && cell.Value is null) throw new FormatException("公式没有缓存结果。 ");
                        if (column.IsRequired && string.IsNullOrWhiteSpace(cell?.Value)) throw new FormatException("不能为空。 ");
                        var value = column.Converter is not null ? column.Converter(cell?.Value) : ConvertValue(cell, column.Property.PropertyType, options.Culture, dateStyles, date1904, options.FormulaMode);
                        if (value is null && (column.IsRequired || column.Property.PropertyType.IsValueType && Nullable.GetUnderlyingType(column.Property.PropertyType) is null))
                            throw new FormatException("转换结果不能为空。 ");
                        var context = new System.ComponentModel.DataAnnotations.ValidationContext(entity)
                        { MemberName = column.Property.Name, DisplayName = column.Name };
                        foreach (var validation in column.ValidationAttributes)
                        {
                            var result = validation.GetValidationResult(value, context);
                            if (result is not null) throw new FormatException(result.ErrorMessage ?? $"{column.Name}校验失败。");
                        }
                        if (column.Validator?.Invoke(value) is { Length: > 0 } error) throw new FormatException(error);
                        column.Property.SetValue(entity, value);
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException && ex is not OutOfMemoryException)
                    { errors.Add(new ExcelImportError(rowNumber, column.Name, cell?.Value, ex.InnerException?.Message ?? ex.Message)); }
                }
                yield return new ExcelRowResult<T>(rowNumber, errors.Count == 0 ? entity : null, errors);
            }
            if (headers is null) throw new InvalidDataException("找不到表头行。 ");
        }
        finally { if (temporary is not null) await temporary.DisposeAsync().ConfigureAwait(false); }
    }

    private static IEnumerable<XElement> Relationships(XDocument document) => document.Root?.Elements(XName.Get("Relationship", XmlPackage.PackageRel)) ?? [];
    private static string Target(string source, XElement relation)
    {
        if ((string?)relation.Attribute("TargetMode") is { } mode && mode != "Internal") throw new InvalidDataException("不支持外部关系。 ");
        return XmlPackage.Resolve(source, (string?)relation.Attribute("Target") ?? throw new InvalidDataException("关系缺少目标。 "));
    }
    private static string Text(XmlReader reader, int limit, bool allText = false)
    {
        var text = new StringBuilder(); var textDepth = -1; var phoneticDepth = -1;
        while (reader.Read())
        {
            if (reader.NodeType == XmlNodeType.Element && reader.LocalName == "rPh") phoneticDepth = reader.Depth;
            if (reader.NodeType == XmlNodeType.EndElement && reader.Depth == phoneticDepth) phoneticDepth = -1;
            if (reader.NodeType == XmlNodeType.Element && reader.LocalName == "t" && !reader.IsEmptyElement) textDepth = reader.Depth;
            if (reader.NodeType == XmlNodeType.EndElement && reader.Depth == textDepth) textDepth = -1;
            if ((allText || textDepth >= 0 && phoneticDepth < 0) && reader.NodeType is XmlNodeType.Text or XmlNodeType.CDATA or XmlNodeType.SignificantWhitespace or XmlNodeType.Whitespace)
            {
                if (reader.Value.Length > limit - text.Length) throw new InvalidDataException("单元格文本超出长度限制。 ");
                text.Append(reader.Value);
            }
        }
        return text.ToString();
    }
    private static int ColumnIndex(string address, int row)
    {
        var index = 0; var i = 0;
        while (i < address.Length && address[i] is >= 'A' and <= 'Z')
        {
            index = checked(index * 26 + address[i++] - 'A' + 1);
            if (index > 16384) throw new InvalidDataException("列地址超出限制。 ");
        }
        if (index == 0 || !int.TryParse(address.AsSpan(i), NumberStyles.None, CultureInfo.InvariantCulture, out var actualRow) || actualRow != row)
            throw new InvalidDataException("单元格地址与行号不一致。 ");
        return index - 1;
    }
    private static bool IsDateFormat(string format)
    {
        var cleaned = Regex.Replace(format, "\"[^\"]*\"|\\\\.|\\[[^\\]]*\\]", "", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
        return cleaned.IndexOfAny(['y', 'Y', 'd', 'D', 'h', 'H', 's', 'S']) >= 0;
    }
    private static object? ConvertValue(Cell? cell, Type target, CultureInfo culture, HashSet<int> dateStyles, bool date1904, ExcelFormulaMode mode)
    {
        var nullable = Nullable.GetUnderlyingType(target); var type = nullable ?? target; var raw = cell?.Value;
        if (type == typeof(string)) return raw;
        if (string.IsNullOrWhiteSpace(raw))
        {
            if (nullable is not null || !target.IsValueType) return null;
            throw new FormatException("非可空字段不能为空。 ");
        }
        if (type == typeof(DateTime) || type == typeof(DateOnly))
        {
            DateTime date;
            if (cell!.Type is null or "n" && dateStyles.Contains(cell.Style) && !(cell.Formula && mode == ExcelFormulaMode.FormulaText))
            {
                var number = double.Parse(raw, CultureInfo.InvariantCulture);
                if (!double.IsFinite(number) || number < 0) throw new FormatException("Excel 日期序列无效。 ");
                if (!date1904 && number is >= 60 and < 61) throw new FormatException("Excel 虚构的 1900-02-29 无法转换为 .NET 日期。 ");
                date = date1904 ? new DateTime(1904, 1, 1).AddDays(number) : DateTime.FromOADate(number < 60 ? number + 1 : number);
            }
            else date = DateTime.Parse(raw, culture, DateTimeStyles.RoundtripKind);
            return type == typeof(DateOnly) ? DateOnly.FromDateTime(date) : date;
        }
        if (type == typeof(bool)) return raw switch { "1" => true, "0" => false, _ => bool.Parse(raw) };
        if (type.IsEnum) return Enum.Parse(type, raw, ignoreCase: true);
        if (type == typeof(Guid)) return Guid.Parse(raw);
        if (type == typeof(DateTimeOffset)) return DateTimeOffset.Parse(raw, culture, DateTimeStyles.RoundtripKind);
        if (type == typeof(TimeOnly)) return TimeOnly.Parse(raw, culture);
        if (type == typeof(TimeSpan)) return TimeSpan.Parse(raw, culture);
        if (type == typeof(decimal))
        {
            // Excel numeric cells use binary floating point with 15 significant decimal digits.
            // Converting through double removes serialization tails; text cells retain exact decimals.
            if (cell!.Type is null or "n" && !(cell.Formula && mode == ExcelFormulaMode.FormulaText))
            {
                var number = double.Parse(raw, NumberStyles.Float, CultureInfo.InvariantCulture);
                return Convert.ToDecimal(number);
            }
            return decimal.Parse(raw, NumberStyles.Float | NumberStyles.AllowThousands, culture);
        }
        return Convert.ChangeType(raw, type, culture);
    }
}
