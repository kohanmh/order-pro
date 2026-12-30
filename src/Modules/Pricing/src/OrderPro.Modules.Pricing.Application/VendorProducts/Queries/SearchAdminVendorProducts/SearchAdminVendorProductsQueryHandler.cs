using OrderPro.Modules.Pricing.Application.VendorProducts.Queries;
using OrderPro.Modules.Pricing.Domain.VendorProducts;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Pricing.Application.VendorProducts.Queries.SearchAdminVendorProducts;

internal sealed class SearchAdminVendorProductsQueryHandler(
    IVendorProductQueryRepository repository,
    ICatalogProductDirectoryApi catalogApi)
    : IQueryHandler<SearchAdminVendorProductsQuery, SearchAdminVendorProductsResponse>
{
    private const int DefaultLimit = 20;
    private const int MaxLimit = 100;

    public async Task<Result<SearchAdminVendorProductsResponse>> Handle(
        SearchAdminVendorProductsQuery request,
        CancellationToken cancellationToken)
    {
        (_, int limit, string normalizedSearch) = PagingNormalizer.Normalize(1, request.Limit, request.Search, DefaultLimit);

        var cursor = VendorProductSearchCursor.Decode(request.Cursor);
        if (!string.IsNullOrWhiteSpace(request.Cursor) && cursor is null)
        {
            return Result.Failure<SearchAdminVendorProductsResponse>(VendorProductErrors.InvalidCursor);
        }

        string? search = normalizedSearch.Length == 0 ? null : normalizedSearch;
        Guid? vendorBranchId = request.VendorBranchId is Guid id && id != Guid.Empty ? id : null;

        Guid[] matchedProductIds = [];
        if (search is not null)
        {
            matchedProductIds =
            [
                .. (await catalogApi.SearchProductIdsAsync(search, cancellationToken))
                    .Where(productId => productId != Guid.Empty)
                    .Distinct()
            ];
        }

        List<VendorProductRow> items = await repository.SearchAdminVendorProductsAsync(search, matchedProductIds, vendorBranchId, request.All ? null : cursor?.CreatedAt, request.All ? null : cursor?.Id, request.All ? MaxLimit : limit + 1, cancellationToken);

        if (request.All)
        {
            return new SearchAdminVendorProductsResponse(
                await MapAsync(items, cancellationToken),
                null,
                false);
        }

        bool hasNextPage = items.Count > limit;
        if (hasNextPage)
        {
            items.RemoveAt(items.Count - 1);
        }

        VendorProductRow? last = items.LastOrDefault();
        string? nextCursor = hasNextPage && last is not null
            ? new VendorProductSearchCursor(last.CreatedAtUtc, last.Id).Encode()
            : null;

        return new SearchAdminVendorProductsResponse(
            await MapAsync(items, cancellationToken),
            nextCursor,
            hasNextPage);
    }

    private async Task<IReadOnlyList<SearchAdminVendorProductResponse>> MapAsync(
        List<VendorProductRow> rows,
        CancellationToken cancellationToken)
    {
        if (rows.Count == 0)
        {
            return [];
        }

        Guid[] productIds = [.. rows.Select(r => r.ProductId).Where(id => id != Guid.Empty).Distinct()];
        IReadOnlyList<CatalogProductLookupItem> products =
            await catalogApi.LookupProductsAsync(productIds, cancellationToken);
        var names = products
            .Where(p => p.Id != Guid.Empty && !string.IsNullOrWhiteSpace(p.Name))
            .GroupBy(p => p.Id)
            .ToDictionary(g => g.Key, g => g.First().Name);

        return rows
            .Select(row => new SearchAdminVendorProductResponse(
                row.Id,
                row.ProductId,
                names.GetValueOrDefault(row.ProductId) ?? string.Empty,
                string.IsNullOrWhiteSpace(row.VendorSku) ? null : row.VendorSku))
            .ToList();
    }

    internal sealed record VendorProductRow(
        Guid Id,
        Guid ProductId,
        string VendorSku,
        DateTime CreatedAtUtc);
}
