using System.Data;
using System.Linq.Expressions;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage;

namespace M.Simple.EntityFrameworkCore;

public static class BatchInsertExtensions
{
    /// <summary>
    /// Immediately inserts simple single-table entities using provider-native bulk copy when available,
    /// otherwise parameterized multi-row INSERT. Does not track entities, return
    /// generated values, call SaveChanges interceptors, or retry. Reuses the current transaction;
    /// otherwise commits each application batch independently. Earlier batches survive later failures.
    /// </summary>
    public static async Task<int> InsertInBatchesAsync<TEntity>(this DbContext context,
        IEnumerable<TEntity> entities, BatchInsertOptions? options = null,
        CancellationToken cancellationToken = default) where TEntity : class
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(entities);
        var batchSize = options?.BatchSize ?? 1000;
        var requestedRows = options?.MaxRowsPerStatement;
        var mode = options?.Mode ?? BatchInsertMode.Auto;
        if (batchSize < 1) throw new ArgumentOutOfRangeException(nameof(options), "BatchSize must be positive.");
        if (requestedRows is < 1) throw new ArgumentOutOfRangeException(nameof(options), "MaxRowsPerStatement must be positive.");
        if (!Enum.IsDefined(mode)) throw new ArgumentOutOfRangeException(nameof(options), "Unknown batch insert mode.");
        cancellationToken.ThrowIfCancellationRequested();

        var (defaultRows, parameterLimit) = context.Database.ProviderName switch
        {
            "Pomelo.EntityFrameworkCore.MySql" => (1000, 60000),
            "Microsoft.EntityFrameworkCore.SqlServer" => (20, 2090),
            _ => throw new NotSupportedException("Batch inserts support Pomelo MySQL and Microsoft SQL Server only.")
        };
        // No automatic retry: replaying a partially committed import could duplicate rows.
        if (context.Database.CreateExecutionStrategy().RetriesOnFailure)
            throw new NotSupportedException("Batch inserts require a context without an automatic retry strategy.");
        if (System.Transactions.Transaction.Current is not null)
            throw new NotSupportedException("Use an explicit DbContext transaction instead of an ambient transaction.");

        var entity = context.Model.FindEntityType(typeof(TEntity))
            ?? throw new InvalidOperationException($"Entity '{typeof(TEntity)}' is not mapped.");
        var tableName = entity.GetTableName();
        var schema = entity.GetSchema();
        if (tableName is null || entity.FindPrimaryKey() is null || entity.BaseType is not null
            || entity.GetDerivedTypes().Any() || entity.IsOwned() || entity.GetComplexProperties().Any()
            || entity.GetMappingFragments(StoreObjectType.Table).Any()
            || entity.GetNavigations().Any(n => n.TargetEntityType.IsOwned())
            || context.Model.GetEntityTypes().Any(other => other != entity
                && other.GetTableName() == tableName && other.GetSchema() == schema))
            throw new NotSupportedException("Batch inserts require a keyed, simple, single-table mapping without inheritance, owned/complex properties or table sharing.");

        var table = StoreObjectIdentifier.Table(tableName, schema);
        var properties = entity.GetProperties().Where(p => p.ValueGenerated == ValueGenerated.Never
            && p.GetBeforeSaveBehavior() == PropertySaveBehavior.Save).ToArray();
        if (properties.Length == 0 || properties.Any(p => p.PropertyInfo?.GetMethod is null
                || p.PropertyInfo.GetIndexParameters().Length != 0 || p.GetColumnName(table) is null))
            throw new NotSupportedException("Insertable columns must be readable CLR properties; shadow/field-only mappings are not supported.");
        var statementRows = Math.Min(Math.Min(requestedRows ?? defaultRows, 1000), parameterLimit / properties.Length);
        if (statementRows < 1) throw new NotSupportedException("Entity has too many columns for one parameterized insert.");
        var getters = properties.Select(p =>
        {
            var parameter = Expression.Parameter(typeof(object));
            var entity = Expression.Convert(parameter, typeof(TEntity));
            return Expression.Lambda<Func<object, object?>>(
                Expression.Convert(Expression.Property(entity, p.PropertyInfo!), typeof(object)), parameter).Compile();
        }).ToArray();
        var mappings = properties.Select(p => p.GetRelationalTypeMapping()).ToArray();
        var columnNames = properties.Select(p => p.GetColumnName(table)!).ToArray();
        var sqlHelper = context.GetService<ISqlGenerationHelper>();
        var prefix = "INSERT INTO " + sqlHelper.DelimitIdentifier(tableName, schema) + " ("
            + string.Join(",", properties.Select(p => sqlHelper.DelimitIdentifier(p.GetColumnName(table)!)))
            + ") VALUES ";
        var connection = context.Database.GetDbConnection();
        var provider = context.Database.ProviderName!;
        var useNativeBulkCopy = false;
        var nativeResolved = false;
        var openedHere = connection.State == ConnectionState.Closed;
        var affected = 0;
        using var iterator = entities.GetEnumerator();
        try
        {
            var exhausted = false;
            while (!exhausted)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var batch = new List<TEntity>();
                while (batch.Count < batchSize)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (!iterator.MoveNext()) { exhausted = true; break; }
                    batch.Add(iterator.Current ?? throw new ArgumentException("Entities cannot contain null.", nameof(entities)));
                }
                if (batch.Count == 0) break;
                if (connection.State == ConnectionState.Closed)
                    await context.Database.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);

                if (!nativeResolved)
                {
                    var available = ProviderBulkCopy.IsAvailable(provider, connection);
                    if (mode == BatchInsertMode.NativeBulkCopy && !available)
                        throw new NotSupportedException("The active provider driver does not expose its native bulk-copy API.");
                    useNativeBulkCopy = available && mode != BatchInsertMode.ParameterizedSql;
                    if (useNativeBulkCopy && provider == "Pomelo.EntityFrameworkCore.MySql")
                    {
                        var clientAllowed = ProviderBulkCopy.HasClientLocalInfile(connection);
                        var serverAllowed = clientAllowed
                            && await ProviderBulkCopy.ServerLocalInfileEnabledAsync(connection,
                                context.Database.CurrentTransaction?.GetDbTransaction(), cancellationToken).ConfigureAwait(false);
                        if (!serverAllowed)
                        {
                            if (mode == BatchInsertMode.NativeBulkCopy)
                                throw new NotSupportedException("MySqlBulkCopy requires AllowLoadLocalInfile=true and server local_infile=ON.");
                            useNativeBulkCopy = false;
                        }
                    }
                    nativeResolved = true;
                }

                await using var ownedTransaction = context.Database.CurrentTransaction is null
                    ? await context.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false) : null;
                if (useNativeBulkCopy)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var timeout = context.Database.GetCommandTimeout() ?? 30;
                    affected = checked(affected + await ProviderBulkCopy.WriteAsync(provider, connection,
                        context.Database.CurrentTransaction!.GetDbTransaction(),
                        sqlHelper.DelimitIdentifier(tableName, schema), properties, columnNames, mappings,
                        getters, batch.Cast<object>().ToArray(), timeout, cancellationToken).ConfigureAwait(false));
                }
                else
                {
                    for (var offset = 0; offset < batch.Count; offset += statementRows)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        await using var command = connection.CreateCommand();
                        command.CommandTimeout = context.Database.GetCommandTimeout() ?? 30;
                        command.Transaction = context.Database.CurrentTransaction!.GetDbTransaction();
                        var sql = new StringBuilder(prefix);
                        var count = Math.Min(statementRows, batch.Count - offset);
                        var parameterIndex = 0;
                        for (var row = 0; row < count; row++)
                        {
                            if (row > 0) sql.Append(',');
                            sql.Append('(');
                            for (var column = 0; column < properties.Length; column++)
                            {
                                if (column > 0) sql.Append(',');
                                var name = "@p" + parameterIndex++;
                                sql.Append(name);
                                command.Parameters.Add(mappings[column].CreateParameter(command, name,
                                    getters[column](batch[offset + row]), properties[column].IsNullable));
                            }
                            sql.Append(')');
                        }
                        command.CommandText = sql.ToString();
                        affected = checked(affected + await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false));
                    }
                }
                if (ownedTransaction is not null)
                    await ownedTransaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            }
        }
        finally
        {
            if (openedHere && connection.State != ConnectionState.Closed)
                await context.Database.CloseConnectionAsync().ConfigureAwait(false);
        }
        return affected;
    }
}
