using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.MarketingIntel.Application.Dashboard.Queries.IntelDashboards;
namespace OrderPro.Modules.MarketingIntel.Application.Dashboard.Queries;

public interface IDashboardQueryRepository : IQueryRepository
{
    Task<IntelDashboard> GetDashboardAsync(CancellationToken cancellationToken);
}
