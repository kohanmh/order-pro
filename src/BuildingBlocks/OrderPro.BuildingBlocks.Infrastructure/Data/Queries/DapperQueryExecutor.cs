using System.Data;
using System.Data.Common;
using System.Diagnostics;
using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;
using OrderPro.BuildingBlocks.Application.Data;

namespace OrderPro.BuildingBlocks.Infrastructure.Data.Queries;

internal sealed class DapperQueryExecutor<TModule>(
    IDbConnectionFactory sharedReadConnections,
    ModuleQueryOptions<TModule> options,
    ILogger<DapperQueryExecutor<TModule>> logger,
    (string QueryId, string Sql)? readTransactionQuery) : IDapperQueryExecutor<TModule>, IReadTransactionExecutor<TModule>
{
    private static readonly ActivitySource Source = new("OrderPro.ReadPersistence");

    public Task<IReadOnlyList<T>> QueryAsync<T>(
        QueryConsistency consistency, string queryId, string sql, object? parameters, CancellationToken cancellationToken) =>
        RunAsync<IReadOnlyList<T>>(consistency, queryId, sql, parameters,
            static async (connection, command) => (await connection.QueryAsync<T>(command)).AsList(),
            static items => items.Count, cancellationToken);

    public Task<T?> QuerySingleOrDefaultAsync<T>(
        QueryConsistency consistency, string queryId, string sql, object? parameters, CancellationToken cancellationToken) =>
        RunAsync(consistency, queryId, sql, parameters,
            static (connection, command) => connection.QuerySingleOrDefaultAsync<T>(command), null, cancellationToken);

    public Task<T> QuerySingleAsync<T>(
        QueryConsistency consistency, string queryId, string sql, object? parameters, CancellationToken cancellationToken) =>
        RunAsync(consistency, queryId, sql, parameters,
            static (connection, command) => connection.QuerySingleAsync<T>(command), null, cancellationToken);

    public Task<T> ExecuteScalarAsync<T>(
        QueryConsistency consistency, string queryId, string sql, object? parameters, CancellationToken cancellationToken) =>
        RunAsync(consistency, queryId, sql, parameters,
            static async (connection, command) => (await connection.ExecuteScalarAsync<T>(command))!, null, cancellationToken);

    Task<TResult> IReadTransactionExecutor<TModule>.ExecuteAsync<TValue, TResult>(
        object parameters,
        Func<TValue, CancellationToken, Task<TResult>> continuation,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(continuation);
        (string queryId, string sql) = readTransactionQuery
            ?? throw new InvalidOperationException("No read transaction query is registered for this module.");

        return RunAsync(QueryConsistency.Strong, queryId, sql, parameters, async (connection, command) =>
        {
            // Disposing the uncommitted SQL Server transaction rolls it back on every exit.
            await using DbTransaction transaction =
                await connection.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
            var lockedRead = new CommandDefinition(command.CommandText, command.Parameters, transaction,
                command.CommandTimeout, CommandType.Text, cancellationToken: cancellationToken);
            TValue value = (await connection.ExecuteScalarAsync<TValue>(lockedRead))!;
            return await continuation(value, cancellationToken);
        }, null, cancellationToken, transactionalRead: true);
    }

    public Task<IReadOnlyList<TResult>> QueryMappedAsync<TFirst, TSecond, TResult>(
        QueryConsistency consistency, string queryId, string sql, object? parameters, Func<TFirst, TSecond, TResult> map,
        string splitOn, CancellationToken cancellationToken) =>
        RunAsync<IReadOnlyList<TResult>>(consistency, queryId, sql, parameters,
            async (connection, command) => (await connection.QueryAsync(command, map, splitOn)).AsList(),
            static items => items.Count, cancellationToken);

    public Task<(THeader? Header, IReadOnlyList<TChild> Children, IReadOnlyList<TRelated> Related)>
        QueryDetailAsync<THeader, TChild, TRelated>(
            QueryConsistency consistency, string queryId, string sql, object? parameters, CancellationToken cancellationToken)
        where THeader : class =>
        RunAsync<(THeader? Header, IReadOnlyList<TChild> Children, IReadOnlyList<TRelated> Related)>(consistency, queryId, sql, parameters,
            static async (connection, command) =>
            {
                await using SqlMapper.GridReader reader = await connection.QueryMultipleAsync(command);
                THeader? header = await reader.ReadSingleOrDefaultAsync<THeader>();
                if (header is null)
                {
                    return (null, [], []);
                }

                return (header, (await reader.ReadAsync<TChild>()).AsList(), (await reader.ReadAsync<TRelated>()).AsList());
            },
            static detail => detail.Header is null ? 0 : 1 + detail.Children.Count + detail.Related.Count,
            cancellationToken);

    public Task<(int TotalCount, IReadOnlyList<T> Items)> QueryPageAsync<T>(
        QueryConsistency consistency, string queryId, string sql, object? parameters, CancellationToken cancellationToken) =>
        RunAsync<(int TotalCount, IReadOnlyList<T> Items)>(consistency, queryId, sql, parameters,
            static async (connection, command) =>
            {
                await using SqlMapper.GridReader reader = await connection.QueryMultipleAsync(command);
                int count = await reader.ReadSingleAsync<int>();
                return (count, (await reader.ReadAsync<T>()).AsList());
            },
            static page => page.Items.Count, cancellationToken);

    public Task<TResult> QueryBatchAsync<TResult>(
        QueryConsistency consistency, string queryId, string sql, object? parameters, QueryResultSet<TResult> mapping, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(mapping);
        return RunAsync(consistency, queryId, sql, parameters,
            async (connection, command) =>
            {
                await using SqlMapper.GridReader reader = await connection.QueryMultipleAsync(command);
                TResult result = await mapping.ReadAsync(reader, cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();
                if (!reader.IsConsumed)
                {
                    throw new InvalidOperationException("The read batch returned more result sets than its mapping requires.");
                }

                return result;
            }, null, cancellationToken, requireSchemaOwnership: true);
    }

    private async Task<T> RunAsync<T>(
        QueryConsistency consistency,
        string queryId,
        string sql,
        object? parameters,
        Func<DbConnection, CommandDefinition, Task<T>> execute,
        Func<T, int>? rowCount,
        CancellationToken cancellationToken,
        bool transactionalRead = false,
        bool requireSchemaOwnership = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sql);
        ArgumentException.ThrowIfNullOrWhiteSpace(queryId);
        if (!queryId.StartsWith(options.ModuleName + ".", StringComparison.Ordinal))
        {
            throw new ArgumentException("Query ID must start with the owning module name.", nameof(queryId));
        }

        cancellationToken.ThrowIfCancellationRequested();
        ReadOnlySqlValidator.Validate(sql,
            transactionalRead || requireSchemaOwnership || options.EnforceSchemaOwnership ? options.Schema : null);
        bool usePrimary = consistency switch
        {
            QueryConsistency.Eventual => false,
            QueryConsistency.Strong => true,
            _ => throw new ArgumentOutOfRangeException(nameof(consistency))
        };
        int commandTimeout = transactionalRead ? 10 : options.CommandTimeoutSeconds;

        using Activity? activity = Source.StartActivity(queryId, ActivityKind.Client);
        activity?.SetTag("orderpro.module", options.ModuleName);
        activity?.SetTag("orderpro.schema", options.Schema);
        activity?.SetTag("orderpro.query.timeout_seconds", commandTimeout);
        activity?.SetTag("orderpro.query.target", usePrimary ? "primary" : "read");
        long start = Stopwatch.GetTimestamp();
        T result;
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            await using DbConnection connection = usePrimary && sharedReadConnections is DbConnectionFactory sqlConnections
                ? await sqlConnections.OpenPrimaryReadConnectionAsync(cancellationToken)
                : await sharedReadConnections.OpenConnectionAsync(cancellationToken);
            if (usePrimary)
            {
                await DbConnectionFactory.EnsurePrimaryAsync(connection, cancellationToken);
            }
            var command = new CommandDefinition(
                sql, BindParameters(queryId, parameters), commandTimeout: commandTimeout,
                commandType: CommandType.Text, flags: CommandFlags.Buffered, cancellationToken: cancellationToken);
            result = await execute(connection, command);
        }
        catch (Exception exception)
        {
            PersistenceFailureInfo failure = PersistenceExceptionClassifier.Classify(exception);
            PersistenceFailure kind = cancellationToken.IsCancellationRequested && exception is SqlException { Number: 0 }
                ? PersistenceFailure.Cancellation
                : failure.Kind;
            activity?.SetTag("orderpro.query.failure", kind.ToString());
            activity?.SetTag("orderpro.query.provider_error", failure.ProviderErrorNumber);
            if (kind != PersistenceFailure.Cancellation)
            {
                activity?.SetStatus(ActivityStatusCode.Error);
            }

            throw;
        }

        double duration = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        int? rows = rowCount?.Invoke(result);
        activity?.SetTag("orderpro.query.rows", rows);
        if (duration >= options.SlowQueryMilliseconds && logger.IsEnabled(LogLevel.Warning))
        {
            logger.LogWarning(
                "Slow read {QueryId} for {Module}. DurationMs: {DurationMs}. Rows: {Rows}. TraceId: {TraceId}",
                queryId, options.ModuleName, duration, rows, Activity.Current?.TraceId.ToString());
        }

        return result;
    }

    private object? BindParameters(string queryId, object? parameters)
    {
        if (parameters is not IReadOnlyDictionary<string, object?> named)
        {
            return parameters;
        }

        var bound = new DynamicParameters();
        foreach ((string name, object? value) in named)
        {
            if (value is QuerySearchTerm term)
            {
                if (!options.NormalizedSearchParameters.Contains((queryId, name)))
                {
                    throw new InvalidOperationException("Normalization is not approved for this query parameter.");
                }

                bound.Add(name, term.NormalizeCollapsed());
            }
            else
            {
                bound.Add(name, value);
            }
        }

        return bound;
    }
}
