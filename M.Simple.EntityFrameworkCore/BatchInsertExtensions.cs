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
    /// Immediately inserts simple single-table entities using parameterized multi-row INSERT.
    /// Supports Pomelo MySQL and Microsoft SQL Server providers. Does not track entities, return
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
        if (batchSize < 1) throw new ArgumentOutOfRangeException(nameof(options), "BatchSize must be positive.");
        if (requestedRows is < 1) throw new ArgumentOutOfRangeException(nameof(options), "MaxRowsPerStatement must be positive.");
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
            var parameter = Expression.Parameter(typeof(TEntity));
            return Expression.Lambda<Func<TEntity, object?>>(
                Expression.Convert(Expression.Property(parameter, p.PropertyInfo!), typeof(object)), parameter).Compile();
        }).ToArray();
        var mappings = properties.Select(p => p.GetRelationalTypeMapping()).ToArray();
        var sqlHelper = context.GetService<ISqlGenerationHelper>();
        var prefix = "INSERT INTO " + sqlHelper.DelimitIdentifier(tableName, schema) + " ("
            + string.Join(",", properties.Select(p => sqlHelper.DelimitIdentifier(p.GetColumnName(table)!)))
            + ") VALUES ";
        var connection = context.Database.GetDbConnection();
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

                await using var ownedTransaction = context.Database.CurrentTransaction is null
                    ? await context.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false) : null;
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
