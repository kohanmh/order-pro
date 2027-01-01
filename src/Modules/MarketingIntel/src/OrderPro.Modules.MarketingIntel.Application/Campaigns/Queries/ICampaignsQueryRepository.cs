using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.MarketingIntel.Application.Campaigns.Queries.CampaignLandings;
using OrderPro.Modules.MarketingIntel.Application.Campaigns.Queries.GetCampaign;
using OrderPro.Modules.MarketingIntel.Application.Campaigns.Queries.ListCampaigns;
using OrderPro.Modules.MarketingIntel.Application.Campaigns.ReadModels;

namespace OrderPro.Modules.MarketingIntel.Application.Campaigns.Queries;

public interface ICampaignsQueryRepository : IQueryRepository
{
    Task<GetCampaignRow?> GetCampaignAsync(Guid id, CancellationToken cancellationToken);

    Task<(int TotalCount, IReadOnlyList<ListCampaignsRow> Rows)> ListCampaignsAsync(string? search, int page, int pageSize, CancellationToken cancellationToken);

    Task<CampaignLanding?> GetLandingAsync(Guid id, CancellationToken cancellationToken);
}
