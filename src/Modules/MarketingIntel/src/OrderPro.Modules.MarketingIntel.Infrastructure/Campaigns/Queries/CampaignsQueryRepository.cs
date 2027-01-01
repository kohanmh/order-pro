using OrderPro.Modules.MarketingIntel.Infrastructure.Database.Queries;
using OrderPro.Modules.MarketingIntel.Application.Campaigns.Queries.CampaignLandings;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.MarketingIntel.Application.Campaigns.Queries;
using OrderPro.Modules.MarketingIntel.Application.Campaigns.Queries.GetCampaign;
using OrderPro.Modules.MarketingIntel.Application.Campaigns.Queries.ListCampaigns;
using OrderPro.Modules.MarketingIntel.Application.Campaigns.ReadModels;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.Campaigns.Queries;

internal sealed class CampaignsQueryRepository(IDapperQueryExecutor<MarketingIntelQueryModule> executor)
    : ICampaignsQueryRepository
{
    public async Task<GetCampaignRow?> GetCampaignAsync(Guid id, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT
                c.Id,
                c.Title,
                c.Objective,
                c.Channel,
                c.Status,
                c.SegmentId,
                s.Name AS SegmentName,
                c.ControlRate,
                c.FrequencyCapCount,
                c.FrequencyCapHours,
                c.MessageTitle,
                c.MessageBody,
                c.VariantBTitle,
                c.VariantBBody,
                c.VariantBRate,
                c.CreatedBy,
                c.ApprovedBy,
                c.ApprovedAtUtc,
                c.KillRequested,
                c.CreatedAtUtc,
                c.UpdatedAtUtc,
                c.LandingUrl AS LandingPath,
                c.BudgetLimit,
                c.BudgetSpent,
                c.CostPerMessage,
                c.MinChurnScore,
                c.MinPropensityScore,
                c.RequireInStockProductId,
                c.Hypothesis,
                c.ScheduledAtUtc,
                c.KpiName,
                c.ConversionWindowDays,
                c.ScenarioType
            FROM [marketingintel].[Campaigns] AS c
            LEFT JOIN [marketingintel].[Segments] AS s ON s.Id = c.SegmentId
            WHERE c.Id = @Id;
            """;

        GetCampaignRow? row = await executor.QuerySingleOrDefaultAsync<GetCampaignRow>(
            QueryConsistency.Strong, "MarketingIntel.GetCampaign", sql, new { Id = id }, cancellationToken);
        return row;
    }

    public async Task<(int TotalCount, IReadOnlyList<ListCampaignsRow> Rows)> ListCampaignsAsync(string? search, int page, int pageSize, CancellationToken cancellationToken)
    {
        const string fromSql =
            """
            FROM [marketingintel].[Campaigns] AS c
            LEFT JOIN [marketingintel].[Segments] AS s ON s.Id = c.SegmentId
            WHERE (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), c.Id) LIKE N'%' + @Search + N'%'
                    OR LOWER(c.Title) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(c.Channel) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(c.Status) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(ISNULL(s.Name, N'')) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(c.Hypothesis) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(c.KpiName) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(c.ScenarioType) LIKE N'%' + LOWER(@Search) + N'%'
                  )
            """;
        var parameters = new
        {
            Search = search,
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        };

        int totalCount = await executor.ExecuteScalarAsync<int>(
            QueryConsistency.Eventual, "MarketingIntel.ListCampaigns.Count", $"SELECT COUNT(*) {fromSql};", parameters, cancellationToken);

        const string dataSql =
            $"""
            SELECT
                c.Id,
                c.Title,
                c.Channel,
                c.Status,
                c.SegmentId,
                s.Name AS SegmentName,
                c.UpdatedAtUtc,
                c.BudgetLimit,
                c.BudgetSpent,
                c.CostPerMessage,
                c.MinChurnScore,
                c.MinPropensityScore,
                c.RequireInStockProductId,
                c.Hypothesis,
                c.ScheduledAtUtc,
                c.KpiName,
                c.ConversionWindowDays,
                c.ScenarioType
            {fromSql}
            ORDER BY c.UpdatedAtUtc DESC, c.Id DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;

        IReadOnlyList<ListCampaignsRow> rows = await executor.QueryAsync<ListCampaignsRow>(
            QueryConsistency.Eventual, "MarketingIntel.ListCampaigns", dataSql,
                parameters, cancellationToken);
        return (totalCount, rows);
    }

    public Task<CampaignLanding?> GetLandingAsync(Guid id, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT Id, LandingUrl AS LandingPath FROM [marketingintel].[Campaigns] WHERE Id = @Id;
            """;
        return executor.QuerySingleOrDefaultAsync<CampaignLanding>(
            QueryConsistency.Strong, "MarketingIntel.GetLanding", sql, new { Id = id }, cancellationToken);
    }
}
