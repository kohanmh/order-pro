using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Inventory.Application.Warehouses.Queries.GetWarehouses;

namespace OrderPro.Modules.Inventory.Application.Warehouses.Commands.CreateWarehouse;

public sealed record CreateWarehouseCommand(string Name, string Code, Guid? VendorBranchId = null)
    : ICommand<WarehouseResponse>;
