using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Engagement.Application.Banners.Queries.GetAdminBanners;

public sealed record GetAdminBannersQuery(
    int Page,
    int PageSize,
    string SearchTerm = "") : IQuery<PaginatedResult<BannerAdminListItemResponse>>;
