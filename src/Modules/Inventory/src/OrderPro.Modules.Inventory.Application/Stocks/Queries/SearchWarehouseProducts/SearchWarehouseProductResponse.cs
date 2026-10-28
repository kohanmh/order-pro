namespace OrderPro.Modules.Inventory.Application.Stocks.Queries.SearchWarehouseProducts;

public sealed record SearchWarehouseProductsResponse(
    IReadOnlyList<SearchWarehouseProductResponse> Items,
    string? NextCursor,
    bool HasNextPage);

public sealed record SearchWarehouseProductResponse(
    Guid Id,
    string Name);
