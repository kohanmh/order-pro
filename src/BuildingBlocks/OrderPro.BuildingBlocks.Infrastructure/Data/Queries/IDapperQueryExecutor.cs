using System.Diagnostics.CodeAnalysis;

namespace OrderPro.BuildingBlocks.Infrastructure.Data.Queries;

/// <summary>Executes reviewed SQL owned by the module. Parameters carry all runtime values.</summary>
[SuppressMessage("Major Code Smell", "S2326", Justification = "TModule identifies the module-specific DI registration.")]
public interface IDapperQueryExecutor<TModule>
{
    Task<IReadOnlyList<T>> QueryAsync<T>(
        string queryId, string sql, object? parameters, CancellationToken cancellationToken);

    Task<T?> QuerySingleOrDefaultAsync<T>(
        string queryId, string sql, object? parameters, CancellationToken cancellationToken);

    Task<T> QuerySingleAsync<T>(
        string queryId, string sql, object? parameters, CancellationToken cancellationToken);

    Task<T> ExecuteScalarAsync<T>(
        string queryId, string sql, object? parameters, CancellationToken cancellationToken);

    Task<T> ExecuteScalarOnPrimaryAsync<T>(
        string queryId, string sql, object? parameters, CancellationToken cancellationToken);

    Task<IReadOnlyList<TResult>> QueryMappedAsync<TFirst, TSecond, TResult>(
        string queryId, string sql, object? parameters, Func<TFirst, TSecond, TResult> map,
        string splitOn, CancellationToken cancellationToken);

    Task<(THeader? Header, IReadOnlyList<TChild> Children, IReadOnlyList<TRelated> Related)>
        QueryDetailAsync<THeader, TChild, TRelated>(
            string queryId, string sql, object? parameters, CancellationToken cancellationToken)
        where THeader : class;

    /// <summary>Reads a count and a page from one batch using the connection's default isolation.</summary>
    Task<(int TotalCount, IReadOnlyList<T> Items)> QueryPageAsync<T>(
        string queryId, string sql, object? parameters, CancellationToken cancellationToken);
}
