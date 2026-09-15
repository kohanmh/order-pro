using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Engagement.Application.Banners.Queries.GetAdminBanners;

public sealed record GetAdminBannersQuery(int Page, int PageSize, string SearchTerm = "")
    : IQuery<PaginatedResult<BannerAdminResponse>>;

public sealed record BannerAdminResponse(
    Guid Id,
    string Title,
    string MediaObjectKey,
    string TargetPath,
    int SortOrder,
    bool IsActive,
    DateTime? StartsAtUtc,
    DateTime? EndsAtUtc,
    DateTime CreatedAtUtc,
    string RowVersion);
