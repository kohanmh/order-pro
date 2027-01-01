using OrderPro.Modules.Engagement.Application.Banners.Queries.GetAdminBanners;

namespace OrderPro.Modules.Engagement.Application.Banners.Queries;

internal interface IBannerQueryRepository : IQueryRepository
{
    Task<(BannerAdminRow? Header, IReadOnlyList<Guid> CustomerIds, IReadOnlyList<Guid> CategoryIds)> GetDetailAsync(Guid id, CancellationToken cancellationToken);
    Task<(int TotalCount, IReadOnlyList<BannerAdminListRow> Items)> GetPageAsync(string term, int page, int pageSize, bool? isActive, DateTime? startsFromUtc, DateTime? startsToUtc, CancellationToken cancellationToken);
    Task<IReadOnlyList<HomepageBannerRow>> GetHomepageAsync(Guid customerId, Guid[] customerCategoryIds, string? search, DateTime now, CancellationToken cancellationToken);
    Task<string?> GetMediaAsync(Guid id, DateTime now, CancellationToken cancellationToken);
}

internal sealed record HomepageBannerRow(Guid Id, string Title, string MediaObjectKey, string TargetPath, int SortOrder);