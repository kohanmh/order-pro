using OrderPro.Modules.Catalog.Domain.Brands;
using OrderPro.Modules.Catalog.Domain.Search;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Catalog.Application.Brands.Queries.SearchBrands;

internal sealed class SearchBrandsQueryHandler(IBrandQueryRepository repository)
    : IQueryHandler<SearchBrandsQuery, SearchBrandsResponse>
{
    private const int DefaultLimit = 20;
    private const int MaxLimit = 100;

    public async Task<Result<SearchBrandsResponse>> Handle(
        SearchBrandsQuery request,
        CancellationToken cancellationToken)
    {
        (_, int limit, string normalizedSearch) = PagingNormalizer.Normalize(1, request.Limit, request.Search, DefaultLimit);

        var cursor = BrandSearchCursor.Decode(request.Cursor);
        if (!string.IsNullOrWhiteSpace(request.Cursor) && cursor is null)
        {
            return Result.Failure<SearchBrandsResponse>(BrandErrors.InvalidCursor);
        }

        string? search = normalizedSearch.Length == 0 ? null : normalizedSearch;
        string normalized = PersianSearchNormalizer.NormalizeCollapsed(search ?? string.Empty);

        List<BrandRow> items = await repository.SearchBrandsAsync(search, normalized, request.All ? null : cursor?.CreatedAt, request.All ? null : cursor?.Id, request.All ? MaxLimit : limit + 1, cancellationToken);

        return Page(items, request.All, limit);
    }

    private static SearchBrandsResponse Page(List<BrandRow> items, bool all, int limit)
    {
        if (all)
        {
            return new SearchBrandsResponse(items.Select(Map).ToList(), null, false);
        }

        bool hasNextPage = items.Count > limit;
        if (hasNextPage)
        {
            items.RemoveAt(items.Count - 1);
        }

        BrandRow? last = items.LastOrDefault();
        string? nextCursor = hasNextPage && last is not null
            ? new BrandSearchCursor(last.CreatedAtUtc, last.Id).Encode()
            : null;

        return new SearchBrandsResponse(items.Select(Map).ToList(), nextCursor, hasNextPage);
    }

    private static SearchBrandResponse Map(BrandRow row) => new(row.Id, row.Name, row.Slug);

    internal sealed record BrandRow(Guid Id, string Name, string Slug, DateTime CreatedAtUtc);
}
