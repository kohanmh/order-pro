namespace OrderPro.BuildingBlocks.Infrastructure.Data.Queries;

#pragma warning disable S2326 // The marker makes each module executor a distinct DI service.
/// <summary>Executes reviewed SQL owned by the module. Parameters carry all runtime values.</summary>
public interface IDapperReadExecutor<TModule>
{
    Task<IReadOnlyList<T>> QueryAsync<T>(
        string queryId, string sql, object? parameters, CancellationToken cancellationToken);

    Task<T?> QuerySingleOrDefaultAsync<T>(
        string queryId, string sql, object? parameters, CancellationToken cancellationToken);

    Task<T> ExecuteScalarAsync<T>(
        string queryId, string sql, object? parameters, CancellationToken cancellationToken);

    /// <summary>Reads a count and a page from one batch using the connection's default isolation.</summary>
    Task<(int TotalCount, IReadOnlyList<T> Items)> QueryPageAsync<T>(
        string queryId, string sql, object? parameters, CancellationToken cancellationToken);
}
#pragma warning restore S2326
