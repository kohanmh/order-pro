using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Engagement.Application.Banners.Queries.GetAdminBanners;

public sealed record GetAdminBannersQuery(
    int Page,
    int PageSize,
    string SearchTerm = "",
    bool? IsActive = null,
    DateTime? StartsFromUtc = null,
    DateTime? StartsToUtc = null) : IQuery<PaginatedResult<BannerAdminListItemResponse>>;
