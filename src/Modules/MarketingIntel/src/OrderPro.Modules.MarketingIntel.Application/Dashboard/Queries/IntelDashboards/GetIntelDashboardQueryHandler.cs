using OrderPro.Modules.MarketingIntel.Application.Dashboard.Queries;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Dashboard.Queries.IntelDashboards;

internal sealed class GetIntelDashboardQueryHandler(IDashboardQueryRepository queries)
    : IQueryHandler<GetIntelDashboardQuery, IntelDashboard>
{
    public async Task<Result<IntelDashboard>> Handle(GetIntelDashboardQuery request, CancellationToken cancellationToken)
    {
        return await queries.GetDashboardAsync(cancellationToken);
    }
}
