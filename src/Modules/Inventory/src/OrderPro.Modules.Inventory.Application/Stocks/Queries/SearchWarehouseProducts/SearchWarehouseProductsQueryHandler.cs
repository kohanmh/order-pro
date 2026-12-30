using OrderPro.Modules.Inventory.Application.Stocks.Queries;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Inventory.Domain.Stock;
using OrderPro.Modules.Inventory.Domain.Warehouses;

namespace OrderPro.Modules.Inventory.Application.Stocks.Queries.SearchWarehouseProducts;

internal sealed class SearchWarehouseProductsQueryHandler(
    IStocksQueryRepository repository,
    ICatalogProductDirectoryApi catalog)
    : IQueryHandler<SearchWarehouseProductsQuery, SearchWarehouseProductsResponse>
{
    private const int DefaultLimit = 20;
    private const int MaxLimit = 100;

    public async Task<Result<SearchWarehouseProductsResponse>> Handle(
        SearchWarehouseProductsQuery request,
        CancellationToken cancellationToken)
    {
        if (request.WarehouseId == Guid.Empty)
        {
            return Result.Failure<SearchWarehouseProductsResponse>(StockErrors.IdentifiersRequired);
        }

        (_, int limit, string normalizedSearch) = PagingNormalizer.Normalize(1, request.Limit, request.Search, DefaultLimit);

        var cursor = WarehouseProductSearchCursor.Decode(request.Cursor);
        if (!string.IsNullOrWhiteSpace(request.Cursor) && cursor is null)
        {
            return Result.Failure<SearchWarehouseProductsResponse>(StockErrors.InvalidCursor);
        }

        string? search = normalizedSearch.Length == 0 ? null : normalizedSearch;

        bool warehouseExists = await repository.SearchWarehouseProductsWarehouseExistsAsync(request.WarehouseId, cancellationToken);
        if (!warehouseExists)
        {
            return Result.Failure<SearchWarehouseProductsResponse>(WarehouseErrors.NotFound(request.WarehouseId));
        }

        Guid[] productIds = [];
        if (search is not null)
        {
            productIds =
            [
                .. (await catalog.SearchProductIdsAsync(search, cancellationToken))
                    .Where(id => id != Guid.Empty)
                    .Distinct()
            ];
            if (productIds.Length == 0)
            {
                return new SearchWarehouseProductsResponse([], null, false);
            }
        }


        List<ProductRow> items = await repository.SearchWarehouseProductsRowsAsync(request.WarehouseId, productIds.Length > 0 ? 1 : 0, productIds.Length > 0 ? productIds : [Guid.Empty], request.All ? (Guid?)null : cursor?.Id, request.All ? MaxLimit : limit + 1, cancellationToken);

        if (request.All)
        {
            return new SearchWarehouseProductsResponse(await MapAsync(items, cancellationToken), null, false);
        }

        bool hasNextPage = items.Count > limit;
        if (hasNextPage)
        {
            items.RemoveAt(items.Count - 1);
        }

        ProductRow? last = items.LastOrDefault();
        string? nextCursor = hasNextPage && last is not null
            ? new WarehouseProductSearchCursor(last.ProductId).Encode()
            : null;

        return new SearchWarehouseProductsResponse(
            await MapAsync(items, cancellationToken),
            nextCursor,
            hasNextPage);
    }

    private async Task<IReadOnlyList<SearchWarehouseProductResponse>> MapAsync(
        List<ProductRow> rows,
        CancellationToken cancellationToken)
    {
        Guid[] ids = [.. rows.Select(row => row.ProductId).Where(id => id != Guid.Empty).Distinct()];
        IReadOnlyList<CatalogProductLookupItem> products = ids.Length == 0
            ? []
            : await catalog.LookupProductsAsync(ids, cancellationToken);
        var names = products
            .Where(item => item.Id != Guid.Empty)
            .GroupBy(item => item.Id)
            .ToDictionary(group => group.Key, group => group.First().Name ?? string.Empty);

        return
        [
            .. rows.Select(row => new SearchWarehouseProductResponse(
                row.ProductId,
                names.GetValueOrDefault(row.ProductId, string.Empty)))
        ];
    }

    internal sealed record ProductRow(Guid ProductId);
}
