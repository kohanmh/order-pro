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
            warehouse.VendorBranchId is Guid id ? [id] : [],
            cancellationToken);

        return Map(warehouse.Id, warehouse.Name, warehouse.Code, warehouse.IsActive, warehouse.VendorBranchId, names);
    }

    internal static async Task<IReadOnlyList<WarehouseResponse>> ComposeAsync(
        IReadOnlyList<WarehouseRow> rows,
        IVendorBranchLookupClient vendorBranches,
        CancellationToken cancellationToken)
    {
        IReadOnlyDictionary<Guid, string> names = await vendorBranches.GetNamesAsync(
            rows.Where(row => row.VendorBranchId.HasValue).Select(row => row.VendorBranchId!.Value).ToArray(),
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
        WarehouseNamedRef? vendorBranch = null;
        if (vendorBranchId is Guid branchId)
        {
            names.TryGetValue(branchId, out string? branchName);
            vendorBranch = new WarehouseNamedRef(branchId, branchName ?? string.Empty);
        }

        return new WarehouseResponse(id, name, code, isActive, vendorBranchId, vendorBranch);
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
