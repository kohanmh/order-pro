using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;

namespace OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;

public sealed record IdempotencyHistoryEntry(Guid Id, string Operation, string IdempotencyKey, Guid ResourceId, DateTime CreatedAtUtc);

public static class CompletedIdempotencyHistory
{
    public static Task<int> CountAsync<TModule>(IDapperQueryExecutor<TModule> executor, string schema, string scope,
        string queryName, string? search, CancellationToken cancellationToken) =>
        executor.ExecuteScalarAsync<int>(QueryConsistency.Eventual, queryName, $"SELECT COUNT(*) {Source(schema)};",
            new { Scope = scope, Search = search }, cancellationToken);

    public static Task<IReadOnlyList<IdempotencyHistoryEntry>> ReadAsync<TModule>(
        IDapperQueryExecutor<TModule> executor, string schema, string scope, string queryName,
        string? search, int offset, int pageSize, CancellationToken cancellationToken) =>
        executor.QueryAsync<IdempotencyHistoryEntry>(QueryConsistency.Eventual, queryName, $"""
            SELECT o.[Id], o.[OperationName] AS [Operation], o.[IdempotencyKey], o.[ResourceId], o.[CompletedAtUtc] AS [CreatedAtUtc]
            {Source(schema)}
            ORDER BY o.[CompletedAtUtc] DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """, new { Scope = scope, Search = search, Offset = offset, PageSize = pageSize }, cancellationToken);

    private static string Source(string schema) => $"""
        FROM [{schema.Replace("]", "]]", StringComparison.Ordinal)}].[IdempotencyRecords] AS o
        WHERE o.ScopeKey = @Scope AND o.CompletedAtUtc IS NOT NULL AND o.ResourceId IS NOT NULL AND (
            @Search IS NULL
            OR o.[OperationName] LIKE N'%' + @Search + N'%'
            OR o.[IdempotencyKey] LIKE N'%' + @Search + N'%'
            OR CONVERT(nvarchar(36), o.[Id]) LIKE N'%' + @Search + N'%'
            OR CONVERT(nvarchar(36), o.[ResourceId]) LIKE N'%' + @Search + N'%')
        """;
}
