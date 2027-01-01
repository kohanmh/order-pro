using OrderPro.Modules.MarketingIntel.Infrastructure.Database.Queries;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.MarketingIntel.Application.CampaignExecutions.Queries;
using OrderPro.Modules.MarketingIntel.Application.CampaignExecutions.ReadModels;
using OrderPro.Modules.MarketingIntel.Application.Operational.Queries.ListCampaignExecutions;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.CampaignExecutions.Queries;

internal sealed class CampaignExecutionsQueryRepository(IDapperQueryExecutor<MarketingIntelQueryModule> executor)
    : ICampaignExecutionsQueryRepository
{
    public async Task<IReadOnlyList<ListOperationalCampaignExecutionsRow>> ListOperationalCampaignExecutionsAsync(string? search, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT TOP (200)
                e.Id,
                e.Status,
                e.SkipReason,
                e.UpdatedAtUtc
            FROM [marketingintel].[CampaignExecutions] AS e
            WHERE (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), e.Id) LIKE N'%' + @Search + N'%'
                    OR LOWER(e.Status) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(e.SkipReason) LIKE N'%' + LOWER(@Search) + N'%'
                    OR CONVERT(nvarchar(36), e.CampaignId) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), e.UserId) LIKE N'%' + @Search + N'%'
                  )
            ORDER BY e.UpdatedAtUtc DESC, e.Id DESC;
            """;

        IReadOnlyList<ListOperationalCampaignExecutionsRow> rows = await executor.QueryAsync<ListOperationalCampaignExecutionsRow>(
            QueryConsistency.Eventual, "MarketingIntel.ListOperationalCampaignExecutions", sql, new { Search = search }, cancellationToken);
        return rows;
    }
}
