using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Inventory.Application.Warehouses.Queries.GetWarehouses;

public sealed record GetWarehousesQuery() : IQuery<IReadOnlyList<WarehouseResponse>>;

public sealed record WarehouseResponse(Guid Id, string Name, string Code, bool IsActive);
