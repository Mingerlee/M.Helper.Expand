using System.Globalization;
using System.Text.Json;
using M.Simple.Expand;

namespace M.Simple.Expand.Test;

[TestClass]
public class JsonTextConverterTests
{
    private static JsonSerializerOptions CreateOptions() => new()
    {
        Converters =
        {
            new LongToStringConverter(), new NullableLongToStringConverter(),
            new SysTextDecimalConverter(), new SysTextDateFormatConverter()
        }
    };

    [DataTestMethod]
    [DataRow(long.MinValue)]
    [DataRow(long.MaxValue)]
    [DataRow(231451632842313728L)]
    public void LongValuesKeepAllDigits(long value)
    {
        var options = CreateOptions();
        var text = value.ToString(CultureInfo.InvariantCulture);
        Assert.AreEqual($"\"{text}\"", JsonSerializer.Serialize(value, options));
        Assert.AreEqual($"\"{text}\"", JsonSerializer.Serialize<long?>(value, options));
        Assert.AreEqual(value, JsonSerializer.Deserialize<long>(text, options));
        Assert.AreEqual(value, JsonSerializer.Deserialize<long>($"\"{text}\"", options));
        Assert.AreEqual((long?)value, JsonSerializer.Deserialize<long?>(text, options));
        Assert.AreEqual((long?)value, JsonSerializer.Deserialize<long?>($"\"{text}\"", options));
    }

    [DataTestMethod]
    [DataRow("null")]
    [DataRow("\"\"")]
    [DataRow("\" \"")]
    [DataRow("\"invalid\"")]
    [DataRow("\"9223372036854775808\"")]
    public void LongEmptyAndInvalidStringsUseRequestedDefaults(string json)
    {
        Assert.AreEqual(0L, JsonSerializer.Deserialize<long>(json, CreateOptions()));
        Assert.IsNull(JsonSerializer.Deserialize<long?>(json, CreateOptions()));
        Assert.AreEqual("null", JsonSerializer.Serialize<long?>(null, CreateOptions()));
    }

    [DataTestMethod]
    [DataRow("true")]
    [DataRow("[]")]
    [DataRow("{}")]
    [DataRow("1.5")]
    [DataRow("9223372036854775808")]
    public void LongRejectsUnsupportedTokensAndInvalidNumbers(string json)
    {
        Assert.ThrowsException<JsonException>(() => JsonSerializer.Deserialize<long>(json, CreateOptions()));
        Assert.ThrowsException<JsonException>(() => JsonSerializer.Deserialize<long?>(json, CreateOptions()));
    }

    [TestMethod]
    public void DecimalSupportsBothInputsAndRoundsOnlyOnOutput()
    {
        var options = CreateOptions();
        Assert.AreEqual(12.345m, JsonSerializer.Deserialize<decimal>("12.345", options));
        Assert.AreEqual(12.345m, JsonSerializer.Deserialize<decimal>("\"12.345\"", options));
        Assert.AreEqual("12.34", JsonSerializer.Serialize(12.345m, options));
        Assert.AreEqual("12.36", JsonSerializer.Serialize(12.355m, options));
        Assert.AreEqual((decimal?)12.345m, JsonSerializer.Deserialize<decimal?>("12.345", options));
        Assert.ThrowsException<JsonException>(() => JsonSerializer.Deserialize<decimal>("\"invalid\"", options));
    }

    [TestMethod]
    public void NullableDateFormatsAndReadsDatesAndEmptyValues()
    {
        var options = CreateOptions();
        var date = new DateTime(2026, 12, 2, 15, 30, 0);
        Assert.AreEqual("\"2026/12/02\"", JsonSerializer.Serialize<DateTime?>(date, options));
        Assert.AreEqual((DateTime?)date.Date, JsonSerializer.Deserialize<DateTime?>("\"2026/12/02\"", options));
        Assert.AreEqual((DateTime?)date, JsonSerializer.Deserialize<DateTime?>("\"2026-12-02T15:30:00\"", options));
        Assert.IsNull(JsonSerializer.Deserialize<DateTime?>("null", options));
        Assert.IsNull(JsonSerializer.Deserialize<DateTime?>("\"\"", options));
        Assert.IsNull(JsonSerializer.Deserialize<DateTime?>("\"invalid\"", options));
        Assert.AreEqual("\"\"", JsonSerializer.Serialize<DateTime?>(null, options));
    }

    [TestMethod]
    public void ConvertersUseInvariantCultureAndLeaveOtherTypesUnchanged()
    {
        var original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            var options = CreateOptions();
            Assert.AreEqual(12.34m, JsonSerializer.Deserialize<decimal>("\"12.34\"", options));
            using var json = JsonDocument.Parse(JsonSerializer.Serialize(new
            {
                Id = 1, Uid = long.MaxValue, OptionalUid = (long?)null,
                Amount = 12.345m, Date = (DateTime?)new DateTime(2026, 12, 2), OtherNumber = 1.25d
            }, options));
            var root = json.RootElement;
            Assert.AreEqual(JsonValueKind.Number, root.GetProperty("Id").ValueKind);
            Assert.AreEqual(long.MaxValue.ToString(CultureInfo.InvariantCulture), root.GetProperty("Uid").GetString());
            Assert.AreEqual(JsonValueKind.Null, root.GetProperty("OptionalUid").ValueKind);
            Assert.AreEqual(12.34m, root.GetProperty("Amount").GetDecimal());
            Assert.AreEqual("2026/12/02", root.GetProperty("Date").GetString());
            Assert.AreEqual(1.25d, root.GetProperty("OtherNumber").GetDouble());
        }
        finally { CultureInfo.CurrentCulture = original; }
    }
}
