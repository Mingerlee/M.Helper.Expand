using System.Data;
using System.Data.Common;
using System.Reflection;
using System.Runtime.ExceptionServices;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage;

namespace M.Simple.EntityFrameworkCore;

internal static class ProviderBulkCopy
{
    public static bool HasClientLocalInfile(DbConnection connection)
    {
        var builder = new DbConnectionStringBuilder { ConnectionString = connection.ConnectionString };
        foreach (string key in builder.Keys)
            if (string.Equals(key.Replace(" ", "").Replace("_", "").Replace("-", ""),
                "AllowLoadLocalInfile", StringComparison.OrdinalIgnoreCase))
                return Convert.ToBoolean(builder[key]);
        return false;
    }

    public static async Task<bool> ServerLocalInfileEnabledAsync(DbConnection connection, DbTransaction? transaction,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT @@GLOBAL.local_infile";
        return Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false)) != 0;
    }

    public static async Task<int> WriteAsync(string provider, DbConnection connection, DbTransaction transaction,
        string destination, IReadOnlyList<IProperty> properties, IReadOnlyList<string> columnNames,
        IReadOnlyList<RelationalTypeMapping> mappings,
        IReadOnlyList<Func<object, object?>> getters, IReadOnlyList<object> entities,
        int timeoutSeconds, CancellationToken cancellationToken)
    {
        using var data = CreateDataTable(properties, columnNames, mappings, getters, entities);
        if (provider == "Pomelo.EntityFrameworkCore.MySql")
            return await WriteMySqlAsync(connection, transaction, destination, data, timeoutSeconds, cancellationToken).ConfigureAwait(false);
        if (provider == "Microsoft.EntityFrameworkCore.SqlServer")
            return await WriteSqlServerAsync(connection, transaction, destination, data, timeoutSeconds, cancellationToken).ConfigureAwait(false);
        throw new NotSupportedException($"No native bulk-copy adapter is available for '{provider}'.");
    }

    private static DataTable CreateDataTable(IReadOnlyList<IProperty> properties,
        IReadOnlyList<string> columnNames, IReadOnlyList<RelationalTypeMapping> mappings, IReadOnlyList<Func<object, object?>> getters,
        IReadOnlyList<object> entities)
    {
        var data = new DataTable();
        for (var column = 0; column < properties.Count; column++)
        {
            var converter = mappings[column].Converter;
            var providerType = converter?.ProviderClrType ?? mappings[column].ClrType;
            data.Columns.Add(new DataColumn(columnNames[column], providerType)
            { AllowDBNull = properties[column].IsNullable });
        }
        foreach (var entity in entities)
        {
            var values = new object[properties.Count];
            for (var column = 0; column < properties.Count; column++)
            {
                var value = getters[column](entity);
                if (value is not null && mappings[column].Converter is { } converter)
                    value = converter.ConvertToProvider(value);
                values[column] = value ?? DBNull.Value;
            }
            data.Rows.Add(values);
        }
        return data;
    }

    public static bool IsAvailable(string provider, DbConnection connection)
        => provider switch
        {
            "Pomelo.EntityFrameworkCore.MySql" => connection.GetType().Assembly.GetType("MySqlConnector.MySqlBulkCopy") is not null,
            "Microsoft.EntityFrameworkCore.SqlServer" => connection.GetType().Assembly.GetType("Microsoft.Data.SqlClient.SqlBulkCopy") is not null,
            _ => false
        };

    private static async Task<int> WriteMySqlAsync(DbConnection connection, DbTransaction transaction,
        string destination, DataTable data, int timeout, CancellationToken token)
    {
        var type = connection.GetType().Assembly.GetType("MySqlConnector.MySqlBulkCopy")
            ?? throw new NotSupportedException("The active MySQL driver does not expose MySqlConnector.MySqlBulkCopy.");
        var instance = Construct(type, connection, transaction);
        Set(instance, "DestinationTableName", destination);
        Set(instance, "BulkCopyTimeout", timeout);
        var mappings = Get(instance, "ColumnMappings");
        var mappingType = type.Assembly.GetType("MySqlConnector.MySqlBulkCopyColumnMapping")!;
        var add = mappings.GetType().GetMethod("Add", [mappingType])
            ?? throw new NotSupportedException("Unsupported MySqlBulkCopy column mapping API.");
        for (var ordinal = 0; ordinal < data.Columns.Count; ordinal++)
        {
            var mapping = Activator.CreateInstance(mappingType)!;
            Set(mapping, "SourceOrdinal", ordinal);
            Set(mapping, "DestinationColumn", data.Columns[ordinal].ColumnName);
            add.Invoke(mappings, [mapping]);
        }
        var task = InvokeAsync(instance, "WriteToServerAsync", data, token);
        var result = await AwaitResultAsync(task).ConfigureAwait(false);
        var warnings = Get(result!, "Warnings");
        if (Convert.ToInt32(Get(warnings, "Count")) != 0)
            throw new InvalidOperationException("MySqlBulkCopy reported data warnings; refusing a potentially lossy insert.");
        return Convert.ToInt32(Get(result!, "RowsInserted"));
    }

    private static async Task<int> WriteSqlServerAsync(DbConnection connection, DbTransaction transaction,
        string destination, DataTable data, int timeout, CancellationToken token)
    {
        var type = connection.GetType().Assembly.GetType("Microsoft.Data.SqlClient.SqlBulkCopy")
            ?? throw new NotSupportedException("The active SQL Server driver does not expose Microsoft.Data.SqlClient.SqlBulkCopy.");
        var optionsType = type.Assembly.GetType("Microsoft.Data.SqlClient.SqlBulkCopyOptions")!;
        var flags = Enum.Parse(optionsType, "CheckConstraints, FireTriggers");
        var instance = Construct(type, connection, flags, transaction);
        try
        {
            Set(instance, "DestinationTableName", destination);
            Set(instance, "BatchSize", data.Rows.Count);
            Set(instance, "BulkCopyTimeout", timeout);
            Set(instance, "EnableStreaming", true);
            var mappings = Get(instance, "ColumnMappings");
            var add = mappings.GetType().GetMethod("Add", [typeof(string), typeof(string)])
                ?? throw new NotSupportedException("Unsupported SqlBulkCopy column mapping API.");
            foreach (DataColumn column in data.Columns)
                add.Invoke(mappings, [column.ColumnName, column.ColumnName]);
            await AwaitResultAsync(InvokeAsync(instance, "WriteToServerAsync", data, token)).ConfigureAwait(false);
            return data.Rows.Count;
        }
        finally
        {
            (instance as IDisposable)?.Dispose();
        }
    }

    private static object Construct(Type type, params object[] args)
    {
        var constructor = type.GetConstructors().FirstOrDefault(c =>
        {
            var parameters = c.GetParameters();
            return parameters.Length == args.Length
                && parameters.Select((p, i) => p.ParameterType.IsInstanceOfType(args[i])).All(x => x);
        });
        return constructor?.Invoke(args)
            ?? throw new NotSupportedException($"Unsupported bulk-copy constructor on '{type.FullName}'.");
    }

    private static object InvokeAsync(object instance, string name, params object[] args)
    {
        var method = instance.GetType().GetMethods().FirstOrDefault(m => m.Name == name
            && m.GetParameters().Length == args.Length
            && m.GetParameters()[0].ParameterType.IsInstanceOfType(args[0])
            && m.GetParameters()[1].ParameterType == typeof(CancellationToken))
            ?? throw new NotSupportedException($"Unsupported bulk-copy method '{name}'.");
        try { return method.Invoke(instance, args)!; }
        catch (TargetInvocationException e) when (e.InnerException is not null)
        { ExceptionDispatchInfo.Capture(e.InnerException).Throw(); throw; }
    }

    private static async Task<object?> AwaitResultAsync(object taskObject)
    {
        if (taskObject is ValueTask valueTask)
        {
            await valueTask.ConfigureAwait(false);
            return null;
        }
        if (taskObject is not Task)
        {
            var type = taskObject.GetType();
            if (!type.IsGenericType || type.GetGenericTypeDefinition() != typeof(ValueTask<>))
                throw new NotSupportedException($"Unsupported bulk-copy awaitable '{type.FullName}'.");
            taskObject = type.GetMethod(nameof(ValueTask<int>.AsTask), Type.EmptyTypes)!.Invoke(taskObject, null)!;
        }
        var task = (Task)taskObject;
        await task.ConfigureAwait(false);
        return task.GetType().IsGenericType ? task.GetType().GetProperty("Result")!.GetValue(task) : null;
    }

    private static object Get(object instance, string name)
        => instance.GetType().GetProperty(name)?.GetValue(instance)
            ?? throw new NotSupportedException($"Bulk-copy property '{name}' is unavailable.");

    private static void Set(object instance, string name, object value)
    {
        var property = instance.GetType().GetProperty(name)
            ?? throw new NotSupportedException($"Bulk-copy property '{name}' is unavailable.");
        property.SetValue(instance, value);
    }
}
