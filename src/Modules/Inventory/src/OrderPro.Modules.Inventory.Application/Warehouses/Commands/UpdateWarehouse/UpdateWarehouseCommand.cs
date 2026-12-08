namespace OrderPro.Modules.Inventory.Application.Warehouses.Commands.UpdateWarehouse;

public sealed record UpdateWarehouseCommand(
    Guid WarehouseId,
    string Name,
    string Code,
    Guid? VendorBranchId = null,
    bool IsActive = true) : ICommand;
