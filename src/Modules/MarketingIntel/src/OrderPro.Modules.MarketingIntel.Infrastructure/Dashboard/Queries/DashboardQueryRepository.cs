using OrderPro.Modules.MarketingIntel.Infrastructure.Database.Queries;
using OrderPro.Modules.MarketingIntel.Application.Dashboard.Queries.IntelDashboards;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.MarketingIntel.Application.Dashboard.Queries;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.Dashboard.Queries;

internal sealed class DashboardQueryRepository(IDapperQueryExecutor<MarketingIntelQueryModule> executor)
    : IDashboardQueryRepository
{
    public Task<IntelDashboard> GetDashboardAsync(CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT
                (SELECT COUNT(*) FROM [marketingintel].[Campaigns]) AS Campaigns,
                (SELECT COUNT(*) FROM [marketingintel].[Segments]) AS Segments,
                (SELECT COUNT(*) FROM [marketingintel].[Journeys]) AS Journeys,
                (SELECT COUNT(*) FROM [marketingintel].[Experiments]) AS Experiments,
                (SELECT COUNT(*) FROM [marketingintel].[BlacklistEntries]) AS Blacklist,
                (SELECT COUNT(*) FROM (SELECT TOP (50) Id FROM [marketingintel].[CustomerEvents]) recent) AS Events;
            """;
        return executor.QuerySingleAsync<IntelDashboard>(
            QueryConsistency.Strong, "MarketingIntel.GetDashboard", sql, null, cancellationToken);
    }
}
