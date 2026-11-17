namespace OrderPro.Modules.Engagement.Application.Banners.Queries.GetAdminBanners;

public sealed record BannerCustomerAdminResponse(Guid Id, string Name);

public sealed record BannerCustomerCategoryAdminResponse(Guid Id, string Name);

public sealed record BannerAdminListItemResponse(
    Guid Id,
    string Title,
    string MediaObjectKey,
    bool IsActive,
    DateTime? StartsAtUtc,
    DateTime? EndsAtUtc,
    string RowVersion);

public sealed record BannerAdminResponse(
    Guid Id,
    string Title,
    string MediaObjectKey,
    bool IsActive,
    DateTime? StartsAtUtc,
    DateTime? EndsAtUtc,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc,
    string RowVersion,
    IReadOnlyList<BannerCustomerAdminResponse> Customers,
    IReadOnlyList<BannerCustomerCategoryAdminResponse> CustomerCategories);
