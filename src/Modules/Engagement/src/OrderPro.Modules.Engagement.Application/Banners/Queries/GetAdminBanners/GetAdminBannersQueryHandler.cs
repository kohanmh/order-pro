using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Engagement.Application.Banners.Queries.GetAdminBanners;

internal sealed class GetAdminBannersQueryHandler(
    IBannerQueryRepository queries,
    IStorageProvider storage)
    : IQueryHandler<GetAdminBannersQuery, PaginatedResult<BannerAdminListItemResponse>>
{
    public async Task<Result<PaginatedResult<BannerAdminListItemResponse>>> Handle(
        GetAdminBannersQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);

        (int totalCount, IReadOnlyList<BannerAdminListRow> rows) = await queries.GetPageAsync(term, page, pageSize, request.IsActive, request.StartsFromUtc, request.StartsToUtc, cancellationToken);
        var items = rows.Select(row => BannerAdminMapping.ToListResponse(row, storage)).ToList();
        return new PaginatedResult<BannerAdminListItemResponse>(items, page, pageSize, totalCount);
    }
}

internal sealed record BannerAdminListRow(
    Guid Id,
    string Title,
    string MediaObjectKey,
    bool IsActive,
    DateTime? StartsAtUtc,
    DateTime? EndsAtUtc,
    byte[] RowVersion);

internal sealed record BannerAdminRow(
    Guid Id,
    string Title,
    string MediaObjectKey,
    bool IsActive,
    DateTime? StartsAtUtc,
    DateTime? EndsAtUtc,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc,
    byte[] RowVersion);

internal static class BannerAdminMapping
{
    public static BannerAdminListItemResponse ToListResponse(
        BannerAdminListRow row,
        IStorageProvider storage) =>
        new(
            row.Id,
            row.Title,
            storage.ToPublicPath(row.MediaObjectKey),
            row.IsActive,
            row.StartsAtUtc,
            row.EndsAtUtc,
            Convert.ToBase64String(row.RowVersion ?? []));

    public static BannerAdminResponse ToResponse(
        BannerAdminRow row,
        IStorageProvider storage,
        IReadOnlyList<Guid>? customerIds = null,
        IReadOnlyList<Guid>? customerCategoryIds = null,
        IReadOnlyDictionary<Guid, string>? customerNames = null,
        IReadOnlyDictionary<Guid, string>? customerCategoryNames = null) =>
        new(
            row.Id,
            row.Title,
            storage.ToPublicPath(row.MediaObjectKey),
            row.IsActive,
            row.StartsAtUtc,
            row.EndsAtUtc,
            row.CreatedAtUtc,
            row.UpdatedAtUtc,
            Convert.ToBase64String(row.RowVersion ?? []),
            [.. (customerIds ?? []).Select(id =>
                new BannerCustomerAdminResponse(
                    id,
                    customerNames?.GetValueOrDefault(id) ?? string.Empty))],
            [.. (customerCategoryIds ?? []).Select(id =>
                new BannerCustomerCategoryAdminResponse(
                    id,
                    customerCategoryNames?.GetValueOrDefault(id) ?? string.Empty))]);
}
