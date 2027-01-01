using OrderPro.Modules.MarketingIntel.Infrastructure.Database.Queries;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.MarketingIntel.Application.JourneyRuns.Queries;
using OrderPro.Modules.MarketingIntel.Application.HostReads.Queries.ListHosts.Responses;
using OrderPro.Modules.MarketingIntel.Application.JourneyRuns.Queries.GetJourneyRun;
using OrderPro.Modules.MarketingIntel.Application.JourneyRuns.Queries.ListJourneyRuns;
using OrderPro.Modules.MarketingIntel.Application.JourneyRuns.Queries.Search;
using OrderPro.Modules.MarketingIntel.Application.JourneyRuns.ReadModels;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.JourneyRuns.Queries;

internal sealed class JourneyRunsQueryRepository(IDapperQueryExecutor<MarketingIntelQueryModule> executor)
    : IJourneyRunsQueryRepository
{
    public async Task<GetJourneyRunRow?> GetJourneyRunAsync(Guid id, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT
                r.Id,
                r.JourneyId,
                j.Name AS JourneyName,
                r.UserId,
                r.CustomerId,
                r.Status,
                r.Step,
                r.WaitUntilUtc,
                r.ContextJson,
                r.CreatedAtUtc,
                r.UpdatedAtUtc
            FROM [marketingintel].[JourneyRuns] AS r
            LEFT JOIN [marketingintel].[Journeys] AS j ON j.Id = r.JourneyId
            WHERE r.Id = @Id;
            """;

        GetJourneyRunRow? row = await executor.QuerySingleOrDefaultAsync<GetJourneyRunRow>(
            QueryConsistency.Strong, "MarketingIntel.GetJourneyRun", sql, new { Id = id }, cancellationToken);
        return row;
    }

    public async Task<IReadOnlyList<ListJourneyRunsRow>> ListJourneyRunsAsync(string? search, bool hasUserMatch, bool hasCustomerMatch, Guid[] matchedUserIds, Guid[] matchedCustomerIds, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT
                r.Id,
                r.JourneyId,
                j.Name AS JourneyName,
                r.UserId,
                r.CustomerId,
                r.Status,
                r.Step,
                r.WaitUntilUtc
            FROM [marketingintel].[JourneyRuns] AS r
            LEFT JOIN [marketingintel].[Journeys] AS j ON j.Id = r.JourneyId
            WHERE (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), r.Id) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), r.JourneyId) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), r.UserId) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), r.CustomerId) LIKE N'%' + @Search + N'%'
                    OR LOWER(ISNULL(j.Name, N'')) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(r.Status) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(r.Step) LIKE N'%' + LOWER(@Search) + N'%'
                    OR (@HasUserMatch = 1 AND r.UserId IN @UserIds)
                    OR (@HasCustomerMatch = 1 AND r.CustomerId IN @CustomerIds)
                  )
            ORDER BY r.UpdatedAtUtc DESC, r.Id DESC;
            """;

        IReadOnlyList<ListJourneyRunsRow> rows = await executor.QueryAsync<ListJourneyRunsRow>(
            QueryConsistency.Eventual, "MarketingIntel.ListJourneyRuns", sql,
                new
                {
                    Search = search,
                    HasUserMatch = hasUserMatch ? 1 : 0,
                    HasCustomerMatch = hasCustomerMatch ? 1 : 0,
                    UserIds = hasUserMatch ? matchedUserIds : [Guid.Empty],
                    CustomerIds = hasCustomerMatch ? matchedCustomerIds : [Guid.Empty]
                }, cancellationToken);
        return rows;
    }

    public async Task<IReadOnlyList<SearchJourneyRunsRow>> SearchJourneyRunsAsync(string? search, DateTime? createdAtUtc, Guid? cursorId, int take, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT
                r.Id,
                COALESCE(j.Name, r.Step) AS Name,
                r.CreatedAtUtc
            FROM [marketingintel].[JourneyRuns] AS r
            LEFT JOIN [marketingintel].[Journeys] AS j ON j.Id = r.JourneyId
            WHERE (
                    @Search IS NULL
                    OR LOWER(COALESCE(j.Name, N'')) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(r.Step) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(r.Status) LIKE N'%' + LOWER(@Search) + N'%'
                  )
              AND (
                    @CreatedAtUtc IS NULL
                    OR r.CreatedAtUtc < @CreatedAtUtc
                    OR (r.CreatedAtUtc = @CreatedAtUtc AND r.Id < @Id)
                  )
            ORDER BY r.CreatedAtUtc DESC, r.Id DESC
            OFFSET 0 ROWS FETCH NEXT @Take ROWS ONLY;
            """;

        IReadOnlyList<SearchJourneyRunsRow> items = await executor.QueryAsync<SearchJourneyRunsRow>(
            QueryConsistency.Eventual, "MarketingIntel.SearchJourneyRuns", sql,
                new
                {
                    Search = search,
                    CreatedAtUtc = createdAtUtc,
                    Id = cursorId,
                    Take = take
                }, cancellationToken);
        return items;
    }
}
