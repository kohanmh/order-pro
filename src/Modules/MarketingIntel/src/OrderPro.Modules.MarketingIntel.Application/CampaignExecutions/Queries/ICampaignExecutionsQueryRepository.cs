using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.MarketingIntel.Application.CampaignExecutions.ReadModels;
using OrderPro.Modules.MarketingIntel.Application.Operational.Queries.ListCampaignExecutions;

namespace OrderPro.Modules.MarketingIntel.Application.CampaignExecutions.Queries;

public interface ICampaignExecutionsQueryRepository : IQueryRepository
{
    Task<IReadOnlyList<ListOperationalCampaignExecutionsRow>> ListOperationalCampaignExecutionsAsync(string? search, CancellationToken cancellationToken);
}
