using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Inventory.Application.Stocks.Queries.SearchWarehouseProducts;

public sealed record SearchWarehouseProductsQuery(
    Guid WarehouseId,
    string? Search,
    bool All,
    int Limit,
    string? Cursor) : IQuery<SearchWarehouseProductsResponse>;
