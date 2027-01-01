using OrderPro.Modules.MarketingIntel.Infrastructure.Database.Queries;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.MarketingIntel.Application.Blacklist.Queries;
using OrderPro.Modules.MarketingIntel.Application.Blacklist.ReadModels;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.Blacklist.Queries;

internal sealed class BlacklistQueryRepository(IDapperQueryExecutor<MarketingIntelQueryModule> executor)
    : IBlacklistQueryRepository
{
    public async Task<(int TotalCount, IReadOnlyList<ListBlacklistRow> Rows)> ListBlacklistAsync(string? search, int page, int pageSize, bool hasUserMatch, Guid[] matchedUserIds, CancellationToken cancellationToken)
    {
        const string fromSql =
            """
            FROM [marketingintel].[BlacklistEntries] AS b
            WHERE (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), b.Id) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), b.UserId) LIKE N'%' + @Search + N'%'
                    OR LOWER(b.Destination) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(b.Reason) LIKE N'%' + LOWER(@Search) + N'%'
                    OR (@HasUserMatch = 1 AND b.UserId IN @UserIds)
                  )
            """;
        var parameters = new
        {
            Search = search,
            HasUserMatch = hasUserMatch ? 1 : 0,
            UserIds = hasUserMatch ? matchedUserIds : [Guid.Empty],
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        };

        int totalCount = await executor.ExecuteScalarAsync<int>(
            QueryConsistency.Eventual, "MarketingIntel.ListBlacklist.Count", $"SELECT COUNT(*) {fromSql};", parameters, cancellationToken);

        const string dataSql =
            $"""
            SELECT
                b.Id,
                b.UserId,
                b.Destination,
                b.Reason,
                b.IsActive
            {fromSql}
            ORDER BY b.CreatedAtUtc DESC, b.Id DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;

        IReadOnlyList<ListBlacklistRow> rows = await executor.QueryAsync<ListBlacklistRow>(
            QueryConsistency.Eventual, "MarketingIntel.ListBlacklist", dataSql,
                parameters, cancellationToken);
        return (totalCount, rows);
    }

    public Task<bool> IsBlacklistedAsync(Guid? userId, string destination, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT CAST(CASE WHEN EXISTS (
                SELECT 1 FROM [marketingintel].[BlacklistEntries]
                WHERE IsActive = 1 AND ((@UserId IS NOT NULL AND UserId = @UserId)
                    OR (LEN(@Destination) > 0 AND Destination = @Destination))
            ) THEN 1 ELSE 0 END AS bit);
            """;
        return executor.ExecuteScalarAsync<bool>(
            QueryConsistency.Strong, "MarketingIntel.IsBlacklisted", sql, new { UserId = userId, Destination = destination.Trim() }, cancellationToken);
    }
}
