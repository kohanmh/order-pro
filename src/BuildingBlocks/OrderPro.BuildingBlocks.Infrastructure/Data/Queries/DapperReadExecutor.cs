using System.Data;
using System.Data.Common;
using System.Diagnostics;
using Dapper;
using Microsoft.Extensions.Logging;
using OrderPro.BuildingBlocks.Application.Data;

namespace OrderPro.BuildingBlocks.Infrastructure.Data.Queries;

internal sealed class DapperReadExecutor<TModule>(
    IDbConnectionFactory sharedReadConnections,
    ModuleReadOptions<TModule> options,
    ILogger<DapperReadExecutor<TModule>> logger) : IDapperReadExecutor<TModule>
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

    public Task<T> ExecuteScalarAsync<T>(
        string queryId, string sql, object? parameters, CancellationToken cancellationToken) =>
        RunAsync(queryId, sql, parameters,
            static async (connection, command) => (await connection.ExecuteScalarAsync<T>(command))!, null, cancellationToken);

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
        CancellationToken cancellationToken)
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
        long start = Stopwatch.GetTimestamp();
        T result;
        try
        {
            IDbConnectionFactory factory = options.DedicatedConnectionFactory ?? sharedReadConnections;
            await using DbConnection connection = await factory.OpenConnectionAsync(cancellationToken);
            var command = new CommandDefinition(
                sql, parameters, commandTimeout: options.CommandTimeoutSeconds,
                commandType: CommandType.Text, flags: CommandFlags.Buffered, cancellationToken: cancellationToken);
            result = await execute(connection, command);
        }
        catch (Exception exception) when (activity is not null)
        {
            PersistenceFailureInfo failure = PersistenceExceptionClassifier.Classify(exception);
            activity.SetTag("orderpro.query.failure", failure.Kind.ToString());
            activity.SetTag("orderpro.query.provider_error", failure.ProviderErrorNumber);
            if (failure.Kind != PersistenceFailure.Cancellation)
            {
                activity.SetStatus(ActivityStatusCode.Error);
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
}
