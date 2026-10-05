using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Inventory.Application.Warehouses.Queries.GetWarehouses;

namespace OrderPro.Modules.Inventory.Application.Warehouses.Commands.UpdateWarehouse;

public sealed record UpdateWarehouseCommand(
    Guid WarehouseId,
    string Name,
    string Code,
    Guid? VendorBranchId = null,
    bool IsActive = true) : ICommand<WarehouseResponse>;
