using OrderPro.Modules.Inventory.Application.Abstractions.Pricing;
using OrderPro.Modules.Inventory.Domain.Warehouses;

namespace OrderPro.Modules.Inventory.Application.Warehouses.Queries.GetWarehouses;

internal static class WarehouseResponseComposer
{
    internal static async Task<WarehouseResponse> ComposeAsync(
        Warehouse warehouse,
        IVendorBranchLookupClient vendorBranches,
        CancellationToken cancellationToken)
    {
        IReadOnlyDictionary<Guid, string> names = await vendorBranches.GetNamesAsync(
            warehouse.VendorBranchId is Guid id && id != Guid.Empty ? [id] : [],
            cancellationToken);

        return Map(warehouse.Id, warehouse.Name, warehouse.Code, warehouse.IsActive, warehouse.VendorBranchId, names);
    }

    internal static async Task<IReadOnlyList<WarehouseResponse>> ComposeAsync(
        IReadOnlyList<WarehouseRow> rows,
        IVendorBranchLookupClient vendorBranches,
        CancellationToken cancellationToken)
    {
        IReadOnlyDictionary<Guid, string> names = await vendorBranches.GetNamesAsync(
            rows
                .Select(row => row.VendorBranchId)
                .Where(id => id is Guid branchId && branchId != Guid.Empty)
                .Select(id => id!.Value)
                .Distinct()
                .ToArray(),
            cancellationToken);

        return rows
            .Select(row => Map(row.Id, row.Name, row.Code, row.IsActive, row.VendorBranchId, names))
            .ToArray();
    }

    private static WarehouseResponse Map(
        Guid id,
        string name,
        string code,
        bool isActive,
        Guid? vendorBranchId,
        IReadOnlyDictionary<Guid, string> names)
    {
        Guid? branchId = vendorBranchId is Guid value && value != Guid.Empty ? value : null;
        WarehouseNamedRef? vendorBranch = branchId is Guid resolved
            ? new WarehouseNamedRef(resolved, names.GetValueOrDefault(resolved) ?? string.Empty)
            : null;

        return new WarehouseResponse(id, name, code, isActive, branchId, vendorBranch);
    }

    internal sealed class WarehouseRow
    {
        public Guid Id { get; init; }
        public string Name { get; init; } = string.Empty;
        public string Code { get; init; } = string.Empty;
        public bool IsActive { get; init; }
        public Guid? VendorBranchId { get; init; }
    }
}
