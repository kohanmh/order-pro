namespace OrderPro.Modules.Engagement.Application.Export.Queries;

internal interface IEngagementExportQueryRepository : IQueryRepository
{
    Task<IReadOnlyList<DiscountExportRow>> GetDiscountsAsync(bool activeOnly, CancellationToken cancellationToken);
    Task<IReadOnlyList<BannerExportRow>> GetBannersAsync(bool activeOnly, CancellationToken cancellationToken);
}

internal sealed record DiscountExportRow(string Code, string Name, string Category, string ValueKind, decimal Value,
    bool IsActive, DateTime? StartsAtUtc, DateTime? EndsAtUtc);

internal sealed record BannerExportRow(string Title, string MediaObjectKey, string TargetPath, int SortOrder,
    bool IsActive, DateTime? StartsAtUtc, DateTime? EndsAtUtc, string? CustomerIds, string? CustomerCategoryIds);