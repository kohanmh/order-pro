using OrderPro.Modules.MarketingIntel.Infrastructure.Database.Queries;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.MarketingIntel.Application.Journeys.Queries;
using OrderPro.Modules.MarketingIntel.Application.Journeys.Queries.GetJourney;
using OrderPro.Modules.MarketingIntel.Application.Journeys.Queries.GetJourneys;
using OrderPro.Modules.MarketingIntel.Application.Journeys.ReadModels;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.Journeys.Queries;

internal sealed class JourneysQueryRepository(IDapperQueryExecutor<MarketingIntelQueryModule> executor)
    : IJourneysQueryRepository
{
    public async Task<GetJourneyRow?> GetJourneyAsync(Guid id, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT
                j.Id,
                j.Name,
                j.DefinitionJson,
                j.TriggerType,
                j.LinkedCampaignId,
                c.Title AS CampaignName,
                j.IsActive,
                j.CreatedAtUtc
            FROM [marketingintel].[Journeys] AS j
            LEFT JOIN [marketingintel].[Campaigns] AS c ON c.Id = j.LinkedCampaignId
            WHERE j.Id = @Id;
            """;

        GetJourneyRow? row = await executor.QuerySingleOrDefaultAsync<GetJourneyRow>(
            QueryConsistency.Strong, "MarketingIntel.GetJourney", sql, new { Id = id }, cancellationToken);
        return row;
    }

    public async Task<(int TotalCount, IReadOnlyList<GetJourneysRow> Rows)> GetJourneysAsync(string? search, int page, int pageSize, bool hasTriggerMatch, string[] matchedTriggers, CancellationToken cancellationToken)
    {
        const string fromSql =
            """
            FROM [marketingintel].[Journeys] AS j
            WHERE (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), j.Id) LIKE N'%' + @Search + N'%'
                    OR LOWER(j.Name) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(j.TriggerType) LIKE N'%' + LOWER(@Search) + N'%'
                    OR (@HasTriggerMatch = 1 AND j.TriggerType IN @Triggers)
                  )
            """;
        var parameters = new
        {
            Search = search,
            HasTriggerMatch = hasTriggerMatch ? 1 : 0,
            Triggers = hasTriggerMatch ? matchedTriggers : [string.Empty],
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        };

        int totalCount = await executor.ExecuteScalarAsync<int>(
            QueryConsistency.Eventual, "MarketingIntel.GetJourneys.Count", $"SELECT COUNT(*) {fromSql};", parameters, cancellationToken);

        const string dataSql =
            $"""
            SELECT
                j.Id,
                j.Name,
                j.TriggerType,
                j.IsActive
            {fromSql}
            ORDER BY j.CreatedAtUtc DESC, j.Id DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;

        IReadOnlyList<GetJourneysRow> rows = await executor.QueryAsync<GetJourneysRow>(
            QueryConsistency.Eventual, "MarketingIntel.GetJourneys", dataSql,
                parameters, cancellationToken);
        return (totalCount, rows);
    }
}
