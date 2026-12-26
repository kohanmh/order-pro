using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.MarketingIntel.Application.Campaigns.Queries.ListCampaigns;

public sealed record ListCampaignsQuery(int Page, int PageSize, string SearchTerm = "")
    : IQuery<PaginatedResult<ListedCampaign>>;
