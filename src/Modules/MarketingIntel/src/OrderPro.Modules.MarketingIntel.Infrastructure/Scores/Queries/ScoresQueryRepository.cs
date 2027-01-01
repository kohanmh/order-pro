using OrderPro.Modules.MarketingIntel.Infrastructure.Database.Queries;
using OrderPro.Modules.MarketingIntel.Application.Customer360.Queries.Customers360;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.MarketingIntel.Application.Scores.Queries;
using OrderPro.Modules.MarketingIntel.Application.HostReads.Queries.ListHosts.Responses;
using OrderPro.Modules.MarketingIntel.Application.Scores.Queries.GetScore;
using OrderPro.Modules.MarketingIntel.Application.Scores.Queries.GetScores;
using OrderPro.Modules.MarketingIntel.Application.Scores.Queries.ListScoreModels;
using OrderPro.Modules.MarketingIntel.Application.Scores.ReadModels;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.Scores.Queries;

internal sealed class ScoresQueryRepository(IDapperQueryExecutor<MarketingIntelQueryModule> executor)
    : IScoresQueryRepository
{
    public async Task<GetScoreRow?> GetScoreAsync(Guid id, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT
                s.Id,
                s.UserId,
                s.CustomerId,
                s.ScoreName,
                s.Value,
                s.Label,
                s.ComputedAtUtc
            FROM [marketingintel].[CustomerScores] AS s
            WHERE s.Id = @Id;
            """;

        GetScoreRow? row = await executor.QuerySingleOrDefaultAsync<GetScoreRow>(
            QueryConsistency.Strong, "MarketingIntel.GetScore", sql, new { Id = id }, cancellationToken);
        return row;
    }

    public async Task<(int TotalCount, IReadOnlyList<GetScoresRow> Rows)> GetScoresAsync(string? search, int page, int pageSize, bool hasCustomerMatch, Guid[] matchedCustomerIds, CancellationToken cancellationToken)
    {
        const string fromSql =
            """
            FROM [marketingintel].[CustomerScores] AS s
            WHERE (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), s.Id) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), s.UserId) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), s.CustomerId) LIKE N'%' + @Search + N'%'
                    OR LOWER(s.ScoreName) LIKE N'%' + LOWER(@Search) + N'%'
                    OR (@HasCustomerMatch = 1 AND s.CustomerId IN @CustomerIds)
                  )
            """;
        var parameters = new
        {
            Search = search,
            HasCustomerMatch = hasCustomerMatch ? 1 : 0,
            CustomerIds = hasCustomerMatch ? matchedCustomerIds : [Guid.Empty],
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        };

        int totalCount = await executor.ExecuteScalarAsync<int>(
            QueryConsistency.Eventual, "MarketingIntel.GetScores.Count", $"SELECT COUNT(*) {fromSql};", parameters, cancellationToken);

        const string dataSql =
            $"""
            SELECT
                s.Id,
                s.UserId,
                s.CustomerId,
                s.ScoreName,
                s.Value,
                s.ComputedAtUtc
            {fromSql}
            ORDER BY s.ComputedAtUtc DESC, s.Id DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;

        IReadOnlyList<GetScoresRow> rows = await executor.QueryAsync<GetScoresRow>(
            QueryConsistency.Eventual, "MarketingIntel.GetScores", dataSql,
                parameters, cancellationToken);
        return (totalCount, rows);
    }

    public async Task<IReadOnlyList<string>> ListScoreModelsAsync(CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT DISTINCT s.ScoreName
            FROM [marketingintel].[CustomerScores] AS s
            ORDER BY s.ScoreName;
            """;

        IReadOnlyList<string> names = await executor.QueryAsync<string>(
            QueryConsistency.Eventual, "MarketingIntel.ListScoreModels", sql, null, cancellationToken);
        return names;
    }

    public Task<IReadOnlyList<ListedScore>> ListScoresForUserAsync(Guid userId, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT ScoreName, Value, ComputedAtUtc
            FROM [marketingintel].[CustomerScores]
            WHERE UserId = @UserId
            ORDER BY ScoreName;
            """;
        return executor.QueryAsync<ListedScore>(
            QueryConsistency.Strong, "MarketingIntel.ListScoresForUser", sql, new { UserId = userId }, cancellationToken);
    }
}
