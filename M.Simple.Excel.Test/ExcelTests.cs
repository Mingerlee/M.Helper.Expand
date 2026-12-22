using System.IO.Compression;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Xlsx = M.Simple.Excel.Excel;

namespace M.Simple.Excel.Test;

[TestClass]
public class ExcelTests
{
    public sealed class Order
    {
        public string? No { get; set; }
        public decimal Amount { get; set; }
        public DateTime Created { get; set; }
        public bool Enabled { get; set; }
        public int? Count { get; set; }
    }
    public sealed class TextRow { public string? Value { get; set; } }
    public sealed class DateRow { public DateTime Value { get; set; } }
    public sealed class NumberRow { public int Value { get; set; } }
    private static async Task<List<ExcelRowResult<T>>> Read<T>(Stream stream, Action<ExcelOptions<T>>? options = null, CancellationToken token = default) where T : class, new()
    {
        var rows = new List<ExcelRowResult<T>>();
        await foreach (var row in Xlsx.ImportAsync(stream, options, token)) rows.Add(row);
        return rows;
    }

    [TestMethod]
    public async Task RoundTripTypesPreservesTextAndStreamOwnership()
    {
        using var stream = new MemoryStream();
        var order = new Order { No = " 001234567890123456789 <&> ", Amount = 12.3456m, Created = new DateTime(2026, 12, 21, 12, 30, 45), Enabled = true };
        await Xlsx.ExportAsync(stream, new[] { order });
        Assert.IsTrue(stream.CanWrite); stream.Position = 0;
        var rows = await Read<Order>(stream);
        Assert.AreEqual(1, rows.Count); Assert.IsTrue(rows[0].IsValid);
        Assert.AreEqual(order.No, rows[0].Value!.No);
        Assert.AreEqual(order.Amount, rows[0].Value!.Amount);
        Assert.AreEqual(order.Created, rows[0].Value!.Created);
        Assert.IsTrue(rows[0].Value!.Enabled); Assert.IsNull(rows[0].Value!.Count);
        Assert.IsTrue(stream.CanRead);
    }

    [TestMethod]
    public async Task MultipleSheetsAndAutomaticSplitHaveValidMetadata()
    {
        using var stream = new MemoryStream();
        using (var book = new ExcelWorkbookWriter(stream))
        {
            await book.WriteSheetAsync(Enumerable.Range(1, 5).Select(i => new TextRow { Value = i.ToString() }), o => { o.SheetName = "订单"; o.MaxRowsPerSheet = 3; });
            await book.WriteSheetAsync(Array.Empty<TextRow>(), o => o.SheetName = "空表");
        }
        stream.Position = 0;
        var result = await Read<TextRow>(stream, o => o.SheetName = "订单_3");
        Assert.AreEqual("5", result.Single().Value!.Value);
        stream.Position = 0;
        using var zip = new ZipArchive(stream, ZipArchiveMode.Read, true);
        using var workbook = zip.GetEntry("xl/workbook.xml")!.Open();
        var doc = XDocument.Load(workbook);
        Assert.AreEqual(4, doc.Descendants(XName.Get("sheet", Main)).Count());
        using var sheet = zip.GetEntry("xl/worksheets/sheet1.xml")!.Open();
        var xml = XDocument.Load(sheet);
        Assert.AreEqual("A1:A3", (string?)xml.Descendants(XName.Get("autoFilter", Main)).Single().Attribute("ref"));
        Assert.IsNotNull(xml.Descendants(XName.Get("pane", Main)).SingleOrDefault());
    }

    [TestMethod]
    public async Task SparseCellsSharedRichTextAndRelationshipPaths()
    {
        using var input = Fixture("<row r='1'><c r='D1' t='s'><v>0</v></c></row><row r='3'><c r='D3' t='s'><v>1</v></c></row>",
            shared: "<si><t>Value</t></si><si><r><t>你</t></r><r><t>好</t></r><rPh sb='0' eb='1'><t>ni</t></rPh></si>");
        var row = (await Read<TextRow>(input)).Single();
        Assert.AreEqual(3, row.RowNumber); Assert.AreEqual("你好", row.Value!.Value);
    }

    [TestMethod]
    public async Task RowErrorsDoNotStopFollowingRows()
    {
        using var input = Fixture(Header + "<row r='2'><c r='A2' t='inlineStr'><is><t>bad</t></is></c></row><row r='3'><c r='A3'><v>42</v></c></row>");
        var rows = await Read<NumberRow>(input);
        Assert.IsFalse(rows[0].IsValid); Assert.IsNull(rows[0].Value);
        Assert.AreEqual("bad", rows[0].Errors.Single().RawValue);
        Assert.AreEqual(42, rows[1].Value!.Value);
    }

    [TestMethod]
    public async Task MappingRequiredConversionAndValidation()
    {
        using var input = Fixture(Header + "<row r='2'><c r='A2' t='inlineStr'><is><t>2个</t></is></c></row><row r='3'><c r='A3' t='inlineStr'><is><t>0个</t></is></c></row>");
        var rows = await Read<NumberRow>(input, o => o.Column(x => x.Value).Title("Value").Required()
            .ConvertUsing(v => int.Parse(v!.TrimEnd('个'))).Validate(v => (int)v! > 0 ? null : "数量必须大于零"));
        Assert.AreEqual(2, rows[0].Value!.Value); Assert.AreEqual("数量必须大于零", rows[1].Errors.Single().Message);
    }

    [TestMethod]
    public async Task FormulaModesAndMissingCache()
    {
        const string body = Header + "<row r='2'><c r='A2'><f>1+1</f><v>2</v></c></row><row r='3'><c r='A3'><f>1+2</f></c></row>";
        using var cached = Fixture(body);
        var numbers = await Read<NumberRow>(cached);
        Assert.AreEqual(2, numbers[0].Value!.Value); Assert.IsFalse(numbers[1].IsValid);
        using var text = Fixture(body);
        Assert.AreEqual("=1+1", (await Read<TextRow>(text, o => o.FormulaMode = ExcelFormulaMode.FormulaText))[0].Value!.Value);
        using var rejected = Fixture(body);
        Assert.IsFalse((await Read<TextRow>(rejected, o => o.FormulaMode = ExcelFormulaMode.Reject))[0].IsValid);
    }

    [TestMethod]
    public async Task DateSystemsAndFictitiousLeapDay()
    {
        const string styles = "<cellXfs count='1'><xf numFmtId='14'/></cellXfs>";
        using var old = Fixture(Header + "<row r='2'><c r='A2' s='0'><v>1</v></c></row><row r='3'><c r='A3' s='0'><v>60</v></c></row>", styles: styles);
        var rows = await Read<DateRow>(old);
        Assert.AreEqual(new DateTime(1900, 1, 1), rows[0].Value!.Value); Assert.IsFalse(rows[1].IsValid);
        using var modern = Fixture(Header + "<row r='2'><c r='A2' s='0'><v>0</v></c></row>", styles: styles, date1904: true);
        Assert.AreEqual(new DateTime(1904, 1, 1), (await Read<DateRow>(modern)).Single().Value!.Value);
    }

    [TestMethod]
    public async Task ExportEarlyDatesAndFormulaLikeText()
    {
        using var dates = new MemoryStream();
        await Xlsx.ExportAsync(dates, new[] { new DateRow { Value = new DateTime(1900, 1, 1) } }); dates.Position = 0;
        Assert.AreEqual(new DateTime(1900, 1, 1), (await Read<DateRow>(dates)).Single().Value!.Value);
        using var text = new MemoryStream();
        await Xlsx.ExportAsync(text, new[] { new TextRow { Value = "=SUM(A1:A2)" } }); text.Position = 0;
        Assert.AreEqual("=SUM(A1:A2)", (await Read<TextRow>(text, o => o.FormulaMode = ExcelFormulaMode.Reject)).Single().Value!.Value);
    }

    [TestMethod]
    public async Task NonSeekableInputAndOutputAndEarlyEnumerationDisposal()
    {
        using var bytes = new MemoryStream();
        using (var output = new ForwardStream(bytes)) await Xlsx.ExportAsync(output, new[] { new TextRow { Value = "ok" } });
        bytes.Position = 0;
        using var input = new ForwardStream(bytes);
        await using (var reader = Xlsx.ImportAsync<TextRow>(input).GetAsyncEnumerator())
        { Assert.IsTrue(await reader.MoveNextAsync()); Assert.AreEqual("ok", reader.Current.Value!.Value); }
        Assert.IsTrue(bytes.CanRead);
    }

    [TestMethod]
    public async Task MissingAndDuplicateHeadersAreFileErrors()
    {
        using var missing = Fixture("<row r='1'><c r='A1' t='inlineStr'><is><t>Other</t></is></c></row>");
        await Assert.ThrowsExceptionAsync<InvalidDataException>(() => Read<TextRow>(missing));
        using var duplicate = Fixture("<row r='1'><c r='A1' t='inlineStr'><is><t>Value</t></is></c><c r='B1' t='inlineStr'><is><t>Value</t></is></c></row>");
        await Assert.ThrowsExceptionAsync<InvalidDataException>(() => Read<TextRow>(duplicate));
    }

    [TestMethod]
    public async Task EnforcesArchiveCellSharedStringAndRowLimits()
    {
        using var archive = Fixture(Header);
        await Assert.ThrowsExceptionAsync<InvalidDataException>(() => Read<TextRow>(archive, o => o.Limits.MaxEntries = 1));
        using var cell = Fixture(Header + "<row r='2'><c r='A2' t='inlineStr'><is><t>123456</t></is></c></row>");
        await Assert.ThrowsExceptionAsync<InvalidDataException>(() => Read<TextRow>(cell, o => o.Limits.MaxCellLength = 5));
        using var shared = Fixture(Header, shared: "<si><t>123456</t></si>");
        await Assert.ThrowsExceptionAsync<InvalidDataException>(() => Read<TextRow>(shared, o => o.Limits.MaxSharedStringCharacters = 5));
        using var row = Fixture(Header + "<row r='3'><c r='A3'><v>1</v></c></row>");
        await Assert.ThrowsExceptionAsync<InvalidDataException>(() => Read<TextRow>(row, o => o.Limits.MaxRows = 2));
        using var size = Fixture(Header);
        await Assert.ThrowsExceptionAsync<InvalidDataException>(() => Read<TextRow>(size, o => o.Limits.MaxUncompressedBytes = 10));
    }

    [TestMethod]
    public async Task ProhibitsDtdAndExternalSheetRelationship()
    {
        using var dtd = Fixture(Header, dtd: true);
        await Assert.ThrowsExceptionAsync<XmlException>(() => Read<TextRow>(dtd));
        using var external = Fixture(Header, external: true);
        await Assert.ThrowsExceptionAsync<InvalidDataException>(() => Read<TextRow>(external));
    }

    [TestMethod]
    public async Task CancellationAndInvalidConfiguration()
    {
        using var stream = new MemoryStream();
        using var cts = new CancellationTokenSource(); cts.Cancel();
        await Assert.ThrowsExceptionAsync<OperationCanceledException>(() => Xlsx.ExportAsync(stream, new[] { new TextRow() }, cancellationToken: cts.Token));
        using var input = Fixture(Header);
        await Assert.ThrowsExceptionAsync<OperationCanceledException>(() => Read<TextRow>(input, token: cts.Token));
        using var invalid = new MemoryStream();
        await Assert.ThrowsExceptionAsync<ArgumentException>(() => Xlsx.ExportAsync(invalid, new[] { new TextRow() }, o => o.SheetName = "invalid/name"));
    }

    [TestMethod]
    public async Task LargeAsyncSourceIsConsumedOnceAndRoundTrips()
    {
        var count = 0;
        async IAsyncEnumerable<NumberRow> Source()
        {
            for (var i = 0; i < 20000; i++) { if (i % 1000 == 0) await Task.Yield(); count++; yield return new NumberRow { Value = i }; }
        }
        using var output = new MemoryStream();
        await Xlsx.ExportAsync(output, Source()); Assert.AreEqual(20000, count); output.Position = 0;
        var actual = 0;
        await foreach (var row in Xlsx.ImportAsync<NumberRow>(output)) { Assert.AreEqual(actual++, row.Value!.Value); }
        Assert.AreEqual(20000, actual);
    }

    [TestMethod]
    public async Task ExcelEscapedTextIsDecodedOnceAndControlsRoundTrip()
    {
        const string text = "literal _x0041_ / control \u0001 / CR\r\n / emoji 😀";
        using var exported = new MemoryStream();
        await Xlsx.ExportAsync(exported, new[] { new TextRow { Value = text } }); exported.Position = 0;
        Assert.AreEqual(text, (await Read<TextRow>(exported)).Single().Value!.Value);
        using var independent = Fixture(Header + "<row r='2'><c r='A2' t='inlineStr'><is><t>_x0041_ _x005F_x0042_</t></is></c></row>");
        Assert.AreEqual("A _x0042_", (await Read<TextRow>(independent)).Single().Value!.Value);
    }

    [TestMethod]
    public async Task ConverterCannotSilentlySetNonNullableValueToDefault()
    {
        using var input = Fixture(Header + "<row r='2'><c r='A2'><v>1</v></c></row>");
        var rows = await Read<NumberRow>(input, o => o.Column(x => x.Value).ConvertUsing(_ => null));
        Assert.IsFalse(rows.Single().IsValid);
    }

    public class TitledBase
    {
        [ExcelColumnTitle("订单号")]
        public virtual string? Value { get; set; }
    }
    public sealed class TitledRow : TitledBase
    {
        public override string? Value { get; set; }
        public int Quantity { get; set; }
    }
    public sealed class DuplicateTitles
    {
        [ExcelColumnTitle("相同")]
        public string? First { get; set; }
        [ExcelColumnTitle("相同")]
        public string? Second { get; set; }
    }

    [TestMethod]
    public async Task AttributeTitlesApplyWithoutConfigurationAndInheritedAttributesAreRead()
    {
        using var output = new MemoryStream();
        await Xlsx.ExportAsync(output, new[] { new TitledRow { Value = "001", Quantity = 2 } });
        output.Position = 0;
        using (var zip = new ZipArchive(output, ZipArchiveMode.Read, true))
        using (var sheet = zip.GetEntry("xl/worksheets/sheet1.xml")!.Open())
        {
            var titles = XDocument.Load(sheet).Descendants(XName.Get("t", Main)).Select(x => x.Value).ToArray();
            CollectionAssert.AreEqual(new[] { "订单号", "Quantity", "001" }, titles);
        }
        output.Position = 0;
        var rows = await Read<TitledRow>(output);
        Assert.AreEqual("001", rows.Single().Value!.Value);
        Assert.AreEqual(2, rows.Single().Value!.Quantity);
        using var independent = Fixture("<row r='1'><c r='A1' t='inlineStr'><is><t>订单号</t></is></c><c r='B1' t='inlineStr'><is><t>Quantity</t></is></c></row><row r='2'><c r='A2' t='inlineStr'><is><t>002</t></is></c><c r='B2'><v>3</v></c></row>");
        Assert.AreEqual("002", (await Read<TitledRow>(independent)).Single().Value!.Value);
    }

    [TestMethod]
    public async Task FluentTitlesOverrideAttributesAndOtherColumnOptionsKeepAttributeTitles()
    {
        using var output = new MemoryStream();
        await Xlsx.ExportAsync(output, new[] { new TitledRow { Value = "001" } }, o => o.Column(x => x.Value).Width(28));
        output.Position = 0;
        var rows = await Read<TitledRow>(output, o => o.Column(x => x.Value).Required());
        Assert.AreEqual("001", rows.Single().Value!.Value);
        using var overridden = new MemoryStream();
        await Xlsx.ExportAsync(overridden, new[] { new TitledRow { Value = "002" } }, o => o.Column(x => x.Value).Title("自定义"));
        overridden.Position = 0;
        Assert.AreEqual("002", (await Read<TitledRow>(overridden, o => o.Column(x => x.Value).Title("自定义"))).Single().Value!.Value);
        overridden.Position = 0;
        await Assert.ThrowsExceptionAsync<InvalidDataException>(() => Read<TitledRow>(overridden, o => o.Column(x => x.Value)));
    }

    [TestMethod]
    public async Task DuplicateAttributeTitlesAreRejectedAndEmptyTitlesAreInvalid()
    {
        Assert.ThrowsException<ArgumentException>(() => new ExcelColumnTitleAttribute(" "));
        using var output = new MemoryStream();
        await Assert.ThrowsExceptionAsync<ArgumentException>(() => Xlsx.ExportAsync(output, new[] { new DuplicateTitles() }));
    }

    [ExcelSheetName("订单")]
    public class ValidatedOrder
    {
        [ExcelColumnTitle("订单号")]
        [System.ComponentModel.DataAnnotations.Required(ErrorMessage = "单号必填")]
        [System.ComponentModel.DataAnnotations.MaxLength(3, ErrorMessage = "单号过长")]
        public string? No { get; set; }
        [System.ComponentModel.DataAnnotations.Range(typeof(decimal), "0", "9999")]
        [ExcelDecimalScale(2)]
        public decimal Amount { get; set; }
        [ExcelDateRange("1900-01-01", "2026-12-31")]
        public DateTime Date { get; set; }
        [System.ComponentModel.DataAnnotations.Range(0, int.MaxValue)]
        public int? Quantity { get; set; }
    }
    public sealed class DerivedValidatedOrder : ValidatedOrder { }

    [TestMethod]
    public async Task NoConfigureUsesSheetAndValidationAttributes()
    {
        using var stream = new MemoryStream();
        await Xlsx.ExportAsync(stream, new[] {
            new ValidatedOrder { No = "001", Amount = 1.23m, Date = new DateTime(2026,12,31,23,59,59) },
            new ValidatedOrder { No = "", Amount = -1.234m, Date = new DateTime(2027,1,1), Quantity = -1 },
            new ValidatedOrder { No = "long", Amount = 1.234m, Date = new DateTime(2026,1,1) }
        });
        stream.Position = 0;
        var rows = await Read<ValidatedOrder>(stream);
        Assert.IsTrue(rows[0].IsValid);
        Assert.IsNull(rows[0].Value!.Quantity);
        Assert.AreEqual(4, rows[1].Errors.Count);
        Assert.AreEqual("单号必填", rows[1].Errors[0].Message);
        Assert.AreEqual(2, rows[2].Errors.Count);
        Assert.AreEqual("单号过长", rows[2].Errors[0].Message);
    }

    [TestMethod]
    public async Task SheetAttributeCanBeOverriddenAndInherited()
    {
        Assert.AreEqual("Sheet1", new ExcelOptions<TextRow>().SheetName);
        Assert.AreEqual("订单", new ExcelOptions<DerivedValidatedOrder>().SheetName);
        using var stream = new MemoryStream();
        await Xlsx.ExportAsync(stream, new[] { new ValidatedOrder { No = "001", Date = DateTime.Today } }, o => o.SheetName = "特殊订单");
        stream.Position = 0;
        Assert.IsTrue((await Read<ValidatedOrder>(stream, o => o.SheetName = "特殊订单")).Single().IsValid);
        stream.Position = 0;
        await Assert.ThrowsExceptionAsync<InvalidDataException>(() => Read<ValidatedOrder>(stream));
    }

    [TestMethod]
    public async Task FluentValidationStillRunsAlongsideAnnotations()
    {
        using var stream = new MemoryStream();
        await Xlsx.ExportAsync(stream, new[] { new ValidatedOrder { No = "001", Date = DateTime.Today } }); stream.Position = 0;
        var rows = await Read<ValidatedOrder>(stream, o => o.Column(x => x.No).Validate(_ => "业务错误"));
        Assert.AreEqual("业务错误", rows.Single().Errors.Single().Message);
    }

    [TestMethod]
    public async Task ConfigureColumnPreservesAllColumnsOrderValuesAndRequiredValidation()
    {
        using var stream = new MemoryStream();
        await Xlsx.ExportAsync(stream, new[] {
            new ValidatedOrder { No = "001", Amount = 1.23m, Date = new DateTime(2026,1,1), Quantity = 7 },
            new ValidatedOrder { No = null, Amount = 2, Date = new DateTime(2026,1,1) }
        }, o => o.ConfigureColumn(x => x.Quantity).Width(120));
        stream.Position = 0;
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Read, true))
        using (var sheet = zip.GetEntry("xl/worksheets/sheet1.xml")!.Open())
        {
            var xml = XDocument.Load(sheet);
            var cols = xml.Descendants(XName.Get("col", Main)).ToArray();
            Assert.AreEqual(4, cols.Length);
            Assert.AreEqual("120", (string?)cols[3].Attribute("width"));
            Assert.AreEqual("18", (string?)cols[0].Attribute("width"));
            var header = xml.Descendants(XName.Get("row", Main)).First().Descendants(XName.Get("t", Main)).Select(t => t.Value).ToArray();
            CollectionAssert.AreEqual(new[] { "订单号", "Amount", "Date", "Quantity" }, header);
        }
        stream.Position = 0;
        var rows = await Read<ValidatedOrder>(stream, o => o.ConfigureColumn(x => x.Quantity).Width(120));
        Assert.AreEqual("001", rows[0].Value!.No);
        Assert.AreEqual(1.23m, rows[0].Value!.Amount);
        Assert.AreEqual(7, rows[0].Value!.Quantity);
        Assert.AreEqual(new DateTime(2026,1,1), rows[0].Value!.Date);
        Assert.AreEqual("单号必填", rows[1].Errors.Single().Message);
    }

    [TestMethod]
    public async Task ConfigureColumnSharesOverridesWithExplicitSelectionAndDoesNotSelectExtraColumns()
    {
        using var stream = new MemoryStream();
        await Xlsx.ExportAsync(stream, new[] { new TitledRow { Value = "001", Quantity = 2 } }, o =>
        {
            o.ConfigureColumn(x => x.Quantity).Width(120);
            o.Column(x => x.Value);
            o.ConfigureColumn(x => x.Value).Title("单号");
        });
        stream.Position = 0;
        var rows = await Read<TitledRow>(stream, o =>
        {
            o.Column(x => x.Value);
            o.ConfigureColumn(x => x.Value).Title("单号");
            o.ConfigureColumn(x => x.Quantity).Width(120);
        });
        Assert.AreEqual("001", rows.Single().Value!.Value);
        Assert.AreEqual(0, rows.Single().Value!.Quantity);
    }

    public sealed class ScaledNumber
    {
        [ExcelDecimalScale(4)]
        public decimal Value { get; set; }
    }

    [TestMethod]
    public async Task NumericSerializationTailsDoNotFailScaleButRealExtraDigitsAndTextDo()
    {
        using var input = Fixture(Header +
            "<row r='2'><c r='A2'><v>12.345599999999999</v></c></row>" +
            "<row r='3'><c r='A3' t='n'><v>24.691199999999998</v></c></row>" +
            "<row r='4'><c r='A4'><v>37.036799999999999</v></c></row>" +
            "<row r='5'><c r='A5'><v>12.34567</v></c></row>" +
            "<row r='6'><c r='A6' t='inlineStr'><is><t>12.345599999999999</t></is></c></row>");
        var rows = await Read<ScaledNumber>(input);
        Assert.AreEqual(12.3456m, rows[0].Value!.Value);
        Assert.AreEqual(24.6912m, rows[1].Value!.Value);
        Assert.AreEqual(37.0368m, rows[2].Value!.Value);
        Assert.IsFalse(rows[3].IsValid);
        Assert.IsFalse(rows[4].IsValid);
        Assert.AreEqual("12.34567", rows[3].Errors.Single().RawValue);
    }

    private const string Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private const string Rel = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private const string Header = "<row r='1'><c r='A1' t='inlineStr'><is><t>Value</t></is></c></row>";
    // 独立手工构造，不依赖被测导出器；使用不同于默认的工作簿和工作表路径。
    private static MemoryStream Fixture(string rows, string? shared = null, string? styles = null, bool date1904 = false, bool dtd = false, bool external = false)
    {
        var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, true))
        {
            void Add(string path, string xml) { using var writer = new StreamWriter(zip.CreateEntry(path).Open(), new UTF8Encoding(false)); writer.Write(xml); }
            Add("_rels/.rels", $"<Relationships xmlns='http://schemas.openxmlformats.org/package/2006/relationships'><Relationship Id='book' Type='{Rel}/officeDocument' Target='custom/book.xml'/></Relationships>");
            Add("custom/book.xml", $"<workbook xmlns='{Main}' xmlns:r='{Rel}'><workbookPr date1904='{(date1904 ? 1 : 0)}'/><sheets><sheet name='Sheet1' sheetId='7' r:id='sheet'/></sheets></workbook>");
            Add("custom/_rels/book.xml.rels", $"<Relationships xmlns='http://schemas.openxmlformats.org/package/2006/relationships'><Relationship Id='sheet' Type='{Rel}/worksheet' Target='{(external ? "https://example.com/sheet.xml" : "../data/table.xml")}' {(external ? "TargetMode='External'" : "")}/>" +
                (shared is null ? "" : $"<Relationship Id='shared' Type='{Rel}/sharedStrings' Target='strings.xml'/>") +
                (styles is null ? "" : $"<Relationship Id='styles' Type='{Rel}/styles' Target='styles.xml'/>") + "</Relationships>");
            Add("data/table.xml", (dtd ? "<!DOCTYPE worksheet [<!ENTITY example 'bad'>]>" : "") + $"<worksheet xmlns='{Main}'><sheetData>{rows}</sheetData></worksheet>");
            if (shared is not null) Add("custom/strings.xml", $"<sst xmlns='{Main}'>{shared}</sst>");
            if (styles is not null) Add("custom/styles.xml", $"<styleSheet xmlns='{Main}'>{styles}</styleSheet>");
        }
        stream.Position = 0; return stream;
    }

    private sealed class ForwardStream(Stream inner) : Stream
    {
        public override bool CanRead => inner.CanRead;
        public override bool CanSeek => false;
        public override bool CanWrite => inner.CanWrite;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() => inner.Flush();
        public override int Read(byte[] buffer, int offset, int count) => inner.Read(buffer, offset, count);
        public override void Write(byte[] buffer, int offset, int count) => inner.Write(buffer, offset, count);
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
    }
}
