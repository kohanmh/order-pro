using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Inventory.Application.Warehouses.Queries.SearchWarehouses;

public sealed record SearchWarehousesQuery(
    string? Search,
    bool All,
    int Limit,
    string? Cursor) : IQuery<SearchWarehousesResponse>;
