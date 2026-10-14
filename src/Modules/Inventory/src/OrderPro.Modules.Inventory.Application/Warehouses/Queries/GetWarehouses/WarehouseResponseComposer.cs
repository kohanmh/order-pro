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
        IReadOnlyList<VendorBranchLookupItem> items = await vendorBranches.GetAsync(
            warehouse.VendorBranchId is Guid id && id != Guid.Empty ? [id] : [],
            cancellationToken);

        return Map(
            warehouse.Id,
            warehouse.Name,
            warehouse.Code,
            warehouse.IsActive,
            warehouse.VendorBranchId,
            Index(items));
    }

    internal static async Task<IReadOnlyList<WarehouseResponse>> ComposeAsync(
        IReadOnlyList<WarehouseRow> rows,
        IVendorBranchLookupClient vendorBranches,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<VendorBranchLookupItem> items = await vendorBranches.GetAsync(
            rows
                .Select(row => row.VendorBranchId)
                .Where(id => id is Guid branchId && branchId != Guid.Empty)
                .Select(id => id!.Value)
                .Distinct()
                .ToArray(),
            cancellationToken);

        Dictionary<Guid, VendorBranchLookupItem> byId = Index(items);

        return rows
            .Select(row => Map(row.Id, row.Name, row.Code, row.IsActive, row.VendorBranchId, byId))
            .ToArray();
    }

    private static WarehouseResponse Map(
        Guid id,
        string name,
        string code,
        bool isActive,
        Guid? vendorBranchId,
        Dictionary<Guid, VendorBranchLookupItem> branches)
    {
        Guid? branchId = vendorBranchId is Guid value && value != Guid.Empty ? value : null;
        if (branchId is not Guid resolved)
        {
            return new WarehouseResponse(id, name, code, isActive);
        }

        branches.TryGetValue(resolved, out VendorBranchLookupItem? lookup);
        WarehouseNamedRef vendorBranch = new(resolved, lookup?.Name ?? string.Empty);
        WarehouseNamedRef? vendor = lookup is not null && lookup.VendorId != Guid.Empty
            ? new WarehouseNamedRef(lookup.VendorId, lookup.VendorName)
            : null;

        return new WarehouseResponse(id, name, code, isActive, vendorBranch, vendor);
    }

    private static Dictionary<Guid, VendorBranchLookupItem> Index(
        IReadOnlyList<VendorBranchLookupItem> items) =>
        items
            .Where(item => item.Id != Guid.Empty)
            .GroupBy(item => item.Id)
            .ToDictionary(group => group.Key, group => group.First());

    internal sealed class WarehouseRow
    {
        public Guid Id { get; init; }
        public string Name { get; init; } = string.Empty;
        public string Code { get; init; } = string.Empty;
        public bool IsActive { get; init; }
        public Guid? VendorBranchId { get; init; }
    }
}
