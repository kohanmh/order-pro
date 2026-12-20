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
    ILogger<DapperQueryExecutor<TModule>> logger) : IDapperQueryExecutor<TModule>
{
    private static readonly ActivitySource Source = new("OrderPro.ReadPersistence");

    public Task<IReadOnlyList<T>> QueryAsync<T>(
        string queryId, string sql, object? parameters, CancellationToken cancellationToken) =>
        RunAsync<IReadOnlyList<T>>(queryId, sql, parameters,
            static async (connection, command) => (await connection.QueryAsync<T>(command)).AsList(),
            static items => items.Count, cancellationToken);

    public Task<T?> QuerySingleOrDefaultAsync<T>(
        string queryId, string sql, object? parameters, CancellationToken cancellationToken) =>
        RunAsync(queryId, sql, parameters,
            static (connection, command) => connection.QuerySingleOrDefaultAsync<T>(command), null, cancellationToken);

    public Task<T> QuerySingleAsync<T>(
        string queryId, string sql, object? parameters, CancellationToken cancellationToken) =>
        RunAsync(queryId, sql, parameters,
            static (connection, command) => connection.QuerySingleAsync<T>(command), null, cancellationToken);

    public Task<T> ExecuteScalarAsync<T>(
        string queryId, string sql, object? parameters, CancellationToken cancellationToken) =>
        RunAsync(queryId, sql, parameters,
            static async (connection, command) => (await connection.ExecuteScalarAsync<T>(command))!, null, cancellationToken);

    public Task<T> ExecuteScalarOnPrimaryAsync<T>(
        string queryId, string sql, object? parameters, CancellationToken cancellationToken) =>
        RunAsync(queryId, sql, parameters,
            static async (connection, command) => (await connection.ExecuteScalarAsync<T>(command))!, null, cancellationToken,
            usePrimary: true);

    public Task<IReadOnlyList<TResult>> QueryMappedAsync<TFirst, TSecond, TResult>(
        string queryId, string sql, object? parameters, Func<TFirst, TSecond, TResult> map,
        string splitOn, CancellationToken cancellationToken) =>
        RunAsync<IReadOnlyList<TResult>>(queryId, sql, parameters,
            async (connection, command) => (await connection.QueryAsync(command, map, splitOn)).AsList(),
            static items => items.Count, cancellationToken);

    public Task<(THeader? Header, IReadOnlyList<TChild> Children, IReadOnlyList<TRelated> Related)>
        QueryDetailAsync<THeader, TChild, TRelated>(
            string queryId, string sql, object? parameters, CancellationToken cancellationToken)
        where THeader : class =>
        RunAsync<(THeader? Header, IReadOnlyList<TChild> Children, IReadOnlyList<TRelated> Related)>(queryId, sql, parameters,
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
        string queryId, string sql, object? parameters, CancellationToken cancellationToken) =>
        RunAsync<(int TotalCount, IReadOnlyList<T> Items)>(queryId, sql, parameters,
            static async (connection, command) =>
            {
                await using SqlMapper.GridReader reader = await connection.QueryMultipleAsync(command);
                int count = await reader.ReadSingleAsync<int>();
                return (count, (await reader.ReadAsync<T>()).AsList());
            },
            static page => page.Items.Count, cancellationToken);

    private async Task<T> RunAsync<T>(
        string queryId,
        string sql,
        object? parameters,
        Func<DbConnection, CommandDefinition, Task<T>> execute,
        Func<T, int>? rowCount,
        CancellationToken cancellationToken,
        bool usePrimary = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sql);
        ArgumentException.ThrowIfNullOrWhiteSpace(queryId);
        if (!queryId.StartsWith(options.ModuleName + ".", StringComparison.Ordinal))
        {
            throw new ArgumentException("Query ID must start with the owning module name.", nameof(queryId));
        }

        using Activity? activity = Source.StartActivity(queryId, ActivityKind.Client);
        activity?.SetTag("orderpro.module", options.ModuleName);
        activity?.SetTag("orderpro.schema", options.Schema);
        activity?.SetTag("orderpro.query.timeout_seconds", options.CommandTimeoutSeconds);
        activity?.SetTag("orderpro.query.target", usePrimary ? "primary" : "read");
        long start = Stopwatch.GetTimestamp();
        T result;
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            IDbConnectionFactory factory = usePrimary
                ? options.PrimaryConnectionFactory ?? throw new InvalidOperationException("The module primary query route is not configured.")
                : options.DedicatedConnectionFactory ?? sharedReadConnections;
            await using DbConnection connection = await factory.OpenConnectionAsync(cancellationToken);
            var command = new CommandDefinition(
                sql, BindParameters(queryId, parameters), commandTimeout: options.CommandTimeoutSeconds,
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
