using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Inventory.Application.Warehouses.Queries.GetWarehouses;

namespace OrderPro.Modules.Inventory.Application.Warehouses.Queries.GetWarehouse;

public sealed record GetWarehouseQuery(Guid WarehouseId) : IQuery<WarehouseResponse>;
