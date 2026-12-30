using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Engagement.Application.Campaigns.Queries.GetAdminPushCampaigns;

public sealed record GetAdminPushCampaignsQuery(
    int Page,
    int PageSize,
    string SearchTerm = "",
    string? Status = null,
    DateTime? CreatedFromUtc = null,
    DateTime? CreatedToUtc = null) : IQuery<PaginatedResult<PushCampaignAdminResponse>>;
