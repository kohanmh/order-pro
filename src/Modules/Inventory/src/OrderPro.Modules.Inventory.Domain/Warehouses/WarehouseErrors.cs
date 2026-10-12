using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Inventory.Domain.Warehouses;

public static class WarehouseErrors
{
    public static Error NotFound(Guid warehouseId) =>
        Error.NotFound("Warehouses.NotFound", $"The warehouse with the identifier {warehouseId} was not found");

    public static readonly Error InvalidText =
        Error.Problem("Warehouses.InvalidText", "Warehouse text is invalid");

    public static readonly Error CodeAlreadyExists =
        Error.Conflict("Warehouses.CodeAlreadyExists", "Warehouse code already exists");

    public static readonly Error Inactive =
        Error.Problem("Warehouses.Inactive", "Warehouse was not found.");

    public static readonly Error InvalidCursor =
        Error.Problem("Warehouses.InvalidCursor", "Cursor value is invalid.");

    public static readonly Error BranchOwnershipLocked =
        Error.Problem("Warehouses.BranchOwnershipLocked", "warehouse_vendor_branch_locked_after_inventory");
}
