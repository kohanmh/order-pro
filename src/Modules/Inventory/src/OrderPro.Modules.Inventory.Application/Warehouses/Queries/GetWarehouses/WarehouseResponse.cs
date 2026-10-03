using System.Text.Json.Serialization;

namespace OrderPro.Modules.Inventory.Application.Warehouses.Queries.GetWarehouses;

public sealed record WarehouseNamedRef(Guid Id, string Name);

public sealed record WarehouseResponse(
    Guid Id,
    string Name,
    string Code,
    bool IsActive,
    Guid? VendorBranchId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    WarehouseNamedRef? VendorBranch);
