using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace M.Simple.Expand;

/// <summary>将 long 输出为字符串，避免 JavaScript 大整数精度丢失；空值或无效字符串读作 0。</summary>
public class LongToStringConverter : JsonConverter<long>
{
    /// <inheritdoc />
    public override bool HandleNull => true;

    /// <inheritdoc />
    public override void Write(Utf8JsonWriter writer, long value, JsonSerializerOptions options)
        => writer.WriteStringValue(value.ToString(CultureInfo.InvariantCulture));

    /// <inheritdoc />
    public override long Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Null) return 0;
        if (reader.TokenType == JsonTokenType.String)
            return long.TryParse(reader.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
                ? value : 0;
        if (reader.TokenType == JsonTokenType.Number && reader.TryGetInt64(out var number)) return number;
        throw new JsonException("无法将当前 JSON 值转换为 long 类型。");
    }
}

/// <summary>将 long? 输出为字符串；空值或无效字符串读作 null。</summary>
public class NullableLongToStringConverter : JsonConverter<long?>
{
    /// <inheritdoc />
    public override bool HandleNull => true;

    /// <inheritdoc />
    public override void Write(Utf8JsonWriter writer, long? value, JsonSerializerOptions options)
    {
        if (value.HasValue) writer.WriteStringValue(value.Value.ToString(CultureInfo.InvariantCulture));
        else writer.WriteNullValue();
    }

    /// <inheritdoc />
    public override long? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Null) return null;
        if (reader.TokenType == JsonTokenType.String)
            return long.TryParse(reader.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
                ? value : null;
        if (reader.TokenType == JsonTokenType.Number && reader.TryGetInt64(out var number)) return number;
        throw new JsonException("无法将当前 JSON 值转换为 long? 类型。");
    }
}

/// <summary>将 decimal 保留两位小数（中点取偶）后输出为 JSON 数字，支持读取数字或数字字符串。</summary>
public class SysTextDecimalConverter : JsonConverter<decimal>
{
    /// <inheritdoc />
    public override decimal Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Number && reader.TryGetDecimal(out var number)) return number;
        if (reader.TokenType == JsonTokenType.String
            && decimal.TryParse(reader.GetString(), NumberStyles.Number | NumberStyles.AllowExponent,
                CultureInfo.InvariantCulture, out var value)) return value;
        throw new JsonException("无法将当前 JSON 值转换为 decimal 类型。");
    }

    /// <inheritdoc />
    public override void Write(Utf8JsonWriter writer, decimal value, JsonSerializerOptions options)
        => writer.WriteNumberValue(Math.Round(value, 2));
}

/// <summary>将 DateTime? 输出为 yyyy/MM/dd，null 输出为空字符串；空值或无效日期读作 null。</summary>
public class SysTextDateFormatConverter : JsonConverter<DateTime?>
{
    /// <inheritdoc />
    public override bool HandleNull => true;

    /// <inheritdoc />
    public override DateTime? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        => reader.TokenType == JsonTokenType.String
            && DateTime.TryParse(reader.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var value)
                ? value : null;

    /// <inheritdoc />
    public override void Write(Utf8JsonWriter writer, DateTime? value, JsonSerializerOptions options)
        => writer.WriteStringValue(value?.ToString("yyyy/MM/dd", CultureInfo.InvariantCulture) ?? "");
}
