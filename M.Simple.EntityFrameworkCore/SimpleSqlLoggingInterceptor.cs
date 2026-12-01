using System.Data.Common;
using System.Diagnostics;
using System.Text.Json;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace M.Simple.EntityFrameworkCore;

/// <summary>Logs EF command completion, failure and cancellation, including sync and async calls.</summary>
public sealed class SimpleSqlLoggingInterceptor(
    ILogger<SimpleSqlLoggingInterceptor> logger,
    IOptions<SimpleSqlLoggingOptions> options) : DbCommandInterceptor
{
    private readonly SimpleSqlLoggingOptions _settings = options.Value;
    private void Completed(DbCommand command, CommandExecutedEventData data)
        => Write(command, data, data.Duration,
            data.Duration >= _settings.SlowCommandThreshold ? LogLevel.Warning : LogLevel.Information,
            "Succeeded", null);

    private void Write(DbCommand command, CommandEventData data, TimeSpan duration,
        LogLevel level, string outcome, Exception? exception)
    {
        // Diagnostics must not turn a successful database operation into an application failure.
        try
        {
            if (!logger.IsEnabled(level)) return;
            var settings = _settings;
            var parameters = command.Parameters.Cast<DbParameter>().Select(p =>
            {
                var metadata = new Dictionary<string, object?>
                {
                    ["Name"] = p.ParameterName, ["Type"] = p.DbType.ToString(),
                    ["Direction"] = p.Direction.ToString(), ["Size"] = p.Size
                };
                if (settings.LogParameterValues)
                    metadata["Value"] = settings.ParameterValueFormatter!(p.ParameterName, p.Value is DBNull ? null : p.Value);
                return metadata;
            });
            logger.Log(level, new EventId(5100, "SimpleEfSql"), exception,
                "EF SQL {Outcome}. DurationMs={DurationMs} CommandId={CommandId} TraceId={TraceId} Context={Context} Database={Database} Sql={Sql} Parameters={Parameters}",
                outcome, duration.TotalMilliseconds, data.CommandId, Activity.Current?.TraceId.ToString(),
                data.Context?.GetType().FullName, command.Connection?.Database,
                Truncate(command.CommandText, settings.MaxSqlLength),
                Truncate(JsonSerializer.Serialize(parameters), settings.MaxParametersLength));
        }
        catch (Exception) { /* Logging/formatting failures must never mask a database result or exception. */ }
    }

    private static string Truncate(string value, int limit)
        => value.Length <= limit ? value : value[..limit] + "…[truncated]";

    public override DbDataReader ReaderExecuted(DbCommand command, CommandExecutedEventData eventData, DbDataReader result)
    { Completed(command, eventData); return result; }
    public override ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command, CommandExecutedEventData eventData,
        DbDataReader result, CancellationToken cancellationToken = default)
    { Completed(command, eventData); return ValueTask.FromResult(result); }
    public override object? ScalarExecuted(DbCommand command, CommandExecutedEventData eventData, object? result)
    { Completed(command, eventData); return result; }
    public override ValueTask<object?> ScalarExecutedAsync(DbCommand command, CommandExecutedEventData eventData,
        object? result, CancellationToken cancellationToken = default)
    { Completed(command, eventData); return ValueTask.FromResult(result); }
    public override int NonQueryExecuted(DbCommand command, CommandExecutedEventData eventData, int result)
    { Completed(command, eventData); return result; }
    public override ValueTask<int> NonQueryExecutedAsync(DbCommand command, CommandExecutedEventData eventData,
        int result, CancellationToken cancellationToken = default)
    { Completed(command, eventData); return ValueTask.FromResult(result); }
    public override void CommandFailed(DbCommand command, CommandErrorEventData eventData)
        => Write(command, eventData, eventData.Duration, LogLevel.Error, "Failed", eventData.Exception);
    public override Task CommandFailedAsync(DbCommand command, CommandErrorEventData eventData, CancellationToken cancellationToken = default)
    { CommandFailed(command, eventData); return Task.CompletedTask; }
    public override void CommandCanceled(DbCommand command, CommandEndEventData eventData)
        => Write(command, eventData, eventData.Duration, LogLevel.Information, "Canceled", null);
    public override Task CommandCanceledAsync(DbCommand command, CommandEndEventData eventData, CancellationToken cancellationToken = default)
    { CommandCanceled(command, eventData); return Task.CompletedTask; }
}
