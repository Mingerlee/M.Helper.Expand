namespace M.Simple.Excel;

/// <summary>解析 Excel 文件的状态，不包含数据库或业务保存状态。</summary>
public enum ExcelImportStatus { Success, ValidationFailed, InvalidWorkbook }

/// <summary>Excel 文件解析和字段校验结果。</summary>
public sealed record ExcelImportResult(
    int Scanned, int InvalidRows, IReadOnlyList<ExcelImportError> Errors,
    ExcelImportStatus Status, string? Message = null);

/// <summary>解析摘要以及通过字段校验的行数据。</summary>
public sealed record ExcelImportData<T>(ExcelImportResult Result, List<T> Datas) where T : class;
