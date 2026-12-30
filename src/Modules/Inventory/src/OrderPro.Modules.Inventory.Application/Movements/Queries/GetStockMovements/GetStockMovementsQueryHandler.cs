using OrderPro.Modules.Inventory.Application.Movements.Queries;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Catalog.PublicApi;

namespace OrderPro.Modules.Inventory.Application.Movements.Queries.GetStockMovements;

internal sealed class GetStockMovementsQueryHandler(
    IMovementsQueryRepository repository,
    ICatalogProductDirectoryApi catalog)
    : IQueryHandler<GetStockMovementsQuery, PaginatedResult<StockMovementResponse>>
{
    public async Task<Result<PaginatedResult<StockMovementResponse>>> Handle(
        GetStockMovementsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);

        Guid[] matchedProductIds = [];
        if (term.Length > 0)
        {
            matchedProductIds =
            [
                .. (await catalog.SearchProductIdsAsync(term, includeInactive: true, cancellationToken))
                    .Where(id => id != Guid.Empty)
                    .Distinct()
            ];
        }

        bool hasSearch = term.Length > 0;
        bool hasProductMatch = matchedProductIds.Length > 0;

        var filter = new
        {
            request.StockId,
            request.ProductId,
            request.WarehouseId,
            request.MovementType,
            request.FromUtc,
            request.ToUtc,
            Search = term,
            HasSearch = hasSearch ? 1 : 0,
            HasProductMatch = hasProductMatch ? 1 : 0,
            ProductIds = hasProductMatch ? matchedProductIds : [Guid.Empty]
        };


        int totalCount = await repository.GetStockMovementsCountAsync(filter.StockId, filter.ProductId, filter.WarehouseId, filter.MovementType, filter.FromUtc, filter.ToUtc, filter.Search, filter.HasSearch, filter.HasProductMatch, filter.ProductIds, cancellationToken);


        List<MovementRow> rows = await repository.GetStockMovementsRowsAsync(request.StockId, request.ProductId, request.WarehouseId, request.MovementType, request.FromUtc, request.ToUtc, filter.Search, filter.HasSearch, filter.HasProductMatch, filter.ProductIds, (page - 1) * pageSize, pageSize, cancellationToken);

        Guid[] productIds = [.. rows.Select(row => row.ProductId).Where(id => id != Guid.Empty).Distinct()];
        Dictionary<Guid, CatalogProductLookupItem> products = productIds.Length == 0
            ? []
            : (await catalog.LookupProductsAsync(productIds, cancellationToken))
                .Where(item => item.Id != Guid.Empty)
                .GroupBy(item => item.Id)
                .ToDictionary(group => group.Key, group => group.First());

        List<StockMovementResponse> items =
        [
            .. rows.Select(row =>
            {
                products.TryGetValue(row.ProductId, out CatalogProductLookupItem? product);
                return new StockMovementResponse(
                    row.Id,
                    row.StockId,
                    row.ProductId,
                    row.WarehouseId,
                    product?.Name ?? string.Empty,
                    row.WarehouseName,
                    row.Quantity,
                    row.MovementType,
                    Direction(row.MovementType),
                    row.IdempotencyKey,
                    row.CorrelationId,
                    row.BalanceAfter,
                    row.CreatedAtUtc);
            })
        ];

        return new PaginatedResult<StockMovementResponse>(items, page, pageSize, totalCount);
    }

    private static string Direction(string movementType) => movementType switch
    {
        "receipt" or "transfer_in" or "release" or "route_settlement" => "in",
        "transfer_out" or "issue" or "damage" or "route_settlement_damaged" => "out",
        _ => "neutral"
    };

    internal sealed record MovementRow(
        Guid Id,
        Guid StockId,
        Guid ProductId,
        Guid WarehouseId,
        string WarehouseName,
        decimal Quantity,
        string MovementType,
        string IdempotencyKey,
        Guid CorrelationId,
        decimal BalanceAfter,
        DateTime CreatedAtUtc);
}
