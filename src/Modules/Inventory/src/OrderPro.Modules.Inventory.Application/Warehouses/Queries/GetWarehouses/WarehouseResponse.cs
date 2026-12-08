namespace OrderPro.Modules.Inventory.Application.Warehouses.Queries.GetWarehouses;

public sealed record WarehouseNamedRef(Guid Id, string Name);

public sealed record WarehouseResponse(
    Guid Id,
    string Name,
    string Code,
    bool IsActive,
    WarehouseNamedRef? VendorBranch = null,
    WarehouseNamedRef? Vendor = null);
