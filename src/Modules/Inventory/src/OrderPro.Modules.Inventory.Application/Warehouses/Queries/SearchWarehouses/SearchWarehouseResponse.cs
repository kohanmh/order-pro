namespace OrderPro.Modules.Inventory.Application.Warehouses.Queries.SearchWarehouses;

public sealed record SearchWarehousesResponse(
    IReadOnlyList<SearchWarehouseResponse> Items,
    string? NextCursor,
    bool HasNextPage);

public sealed record SearchWarehouseResponse(
    Guid Id,
    string Name);
