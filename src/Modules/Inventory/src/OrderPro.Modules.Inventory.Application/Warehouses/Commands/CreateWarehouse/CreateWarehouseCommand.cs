using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Inventory.Application.Warehouses.Commands.CreateWarehouse;

public sealed record CreateWarehouseCommand(string Name, string Code, Guid? VendorBranchId = null)
    : ICommand<Guid>;
