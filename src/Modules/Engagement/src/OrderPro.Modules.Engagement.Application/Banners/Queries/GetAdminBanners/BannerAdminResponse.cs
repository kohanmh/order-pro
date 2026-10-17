namespace OrderPro.Modules.Engagement.Application.Banners.Queries.GetAdminBanners;

public sealed record BannerAdminResponse(
    Guid Id,
    string Title,
    string MediaObjectKey,
    bool IsActive,
    DateTime? StartsAtUtc,
    DateTime? EndsAtUtc,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc,
    string RowVersion);
