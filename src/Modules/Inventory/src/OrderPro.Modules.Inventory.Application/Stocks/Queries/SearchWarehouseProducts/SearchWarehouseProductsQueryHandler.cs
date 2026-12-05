using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Application.Abstractions.Catalog;
using OrderPro.Modules.Inventory.Domain.Stock;
using OrderPro.Modules.Inventory.Domain.Warehouses;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Inventory.Application.Stocks.Queries.SearchWarehouseProducts;

internal sealed class SearchWarehouseProductsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICatalogClient catalog)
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

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        bool warehouseExists = await connection.QuerySingleOrDefaultAsync<bool>(
            new CommandDefinition(
                """
                SELECT CAST(1 AS bit)
                FROM [inventory].Warehouses AS w
                WHERE w.[Id] = @WarehouseId
                  AND w.[IsActive] = 1;
                """,
                new { request.WarehouseId },
                cancellationToken: cancellationToken));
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

        const string sql =
            """
            SELECT
                s.[ProductId]
            FROM [inventory].Stocks AS s
            WHERE s.[WarehouseId] = @WarehouseId
              AND s.[IsActive] = 1
              AND (@HasProductFilter = 0 OR s.[ProductId] IN @ProductIds)
              AND (
                    @CursorId IS NULL
                    OR s.[ProductId] > @CursorId
                  )
            ORDER BY
                s.[ProductId] ASC
            OFFSET 0 ROWS
            FETCH NEXT @Take ROWS ONLY;
            """;

        List<ProductRow> items = (await connection.QueryAsync<ProductRow>(
            new CommandDefinition(
                sql,
                new
                {
                    request.WarehouseId,
                    HasProductFilter = productIds.Length > 0 ? 1 : 0,
                    ProductIds = productIds.Length > 0 ? productIds : [Guid.Empty],
                    CursorId = request.All ? (Guid?)null : cursor?.Id,
                    Take = request.All ? MaxLimit : limit + 1
                },
                cancellationToken: cancellationToken)))
            .AsList();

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
        IReadOnlyList<ProductLookupDto> products = ids.Length == 0
            ? []
            : await catalog.GetProductsAsync(ids, cancellationToken);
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

    private sealed record ProductRow(Guid ProductId);
}
