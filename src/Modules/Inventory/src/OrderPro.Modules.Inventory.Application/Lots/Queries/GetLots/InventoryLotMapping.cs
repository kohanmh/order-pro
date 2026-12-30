using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Inventory.Domain.Lots;
using OrderPro.Modules.Inventory.Domain.Warehouses;

namespace OrderPro.Modules.Inventory.Application.Lots.Queries.GetLots;

internal static class InventoryLotMapping
{
    internal static async Task<IReadOnlyDictionary<Guid, string>> LoadProductNamesAsync(
        ICatalogProductDirectoryApi catalog,
        IEnumerable<Guid> productIds,
        CancellationToken cancellationToken)
    {
        Guid[] ids = [.. productIds.Where(id => id != Guid.Empty).Distinct()];
        if (ids.Length == 0)
        {
            return new Dictionary<Guid, string>();
        }

        IReadOnlyList<CatalogProductLookupItem> products = await catalog.LookupProductsAsync(ids, cancellationToken);
        return products
            .Where(item => item.Id != Guid.Empty)
            .GroupBy(item => item.Id)
            .ToDictionary(group => group.Key, group => group.First().Name ?? string.Empty);
    }

    internal static async Task<InventoryLotResponse> MapAsync(
        InventoryLot lot,
        IWarehouseCommandRepository warehouses,
        ICatalogProductDirectoryApi catalog,
        CancellationToken cancellationToken)
    {
        Warehouse? warehouse = await warehouses.GetByIdAsync(lot.WarehouseId, cancellationToken);
        IReadOnlyDictionary<Guid, string> productNames = await LoadProductNamesAsync(
            catalog,
            [lot.ProductId],
            cancellationToken);

        return Map(
            lot,
            NameOf(productNames, lot.ProductId),
            warehouse?.Name ?? string.Empty);
    }

    internal static InventoryLotResponse Map(InventoryLot lot, string productName, string warehouseName) =>
        new(
            lot.Id,
            lot.LotNumber,
            lot.ManufacturedAt,
            lot.ExpiresAt,
            lot.Quantity,
            lot.ReservedQuantity,
            lot.AvailableQuantity,
            lot.UnitCost,
            lot.Status.ToString(),
            lot.SupplierReference,
            lot.QuarantineReason,
            Convert.ToBase64String(lot.RowVersion ?? []),
            new InventoryLotNamedRef(lot.ProductId, productName),
            new InventoryLotNamedRef(lot.WarehouseId, warehouseName));

    internal static InventoryLotResponse Map(LotRow row, IReadOnlyDictionary<Guid, string> productNames) =>
        new(
            row.Id,
            row.LotNumber,
            row.ManufacturedAt.HasValue ? DateOnly.FromDateTime(row.ManufacturedAt.Value) : null,
            row.ExpiresAt.HasValue ? DateOnly.FromDateTime(row.ExpiresAt.Value) : null,
            row.Quantity,
            row.ReservedQuantity,
            row.AvailableQuantity,
            row.UnitCost,
            row.Status,
            row.SupplierReference,
            row.QuarantineReason,
            Convert.ToBase64String(row.RowVersion),
            new InventoryLotNamedRef(row.ProductId, NameOf(productNames, row.ProductId)),
            new InventoryLotNamedRef(row.WarehouseId, row.WarehouseName ?? string.Empty));

    private static string NameOf(IReadOnlyDictionary<Guid, string> names, Guid id) =>
        names.TryGetValue(id, out string? name) ? name : string.Empty;

    internal sealed class LotRow
    {
        public Guid Id { get; init; }
        public Guid ProductId { get; init; }
        public Guid WarehouseId { get; init; }
        public string? WarehouseName { get; init; }
        public string LotNumber { get; init; } = string.Empty;
        public DateTime? ManufacturedAt { get; init; }
        public DateTime? ExpiresAt { get; init; }
        public decimal Quantity { get; init; }
        public decimal ReservedQuantity { get; init; }
        public decimal AvailableQuantity { get; init; }
        public decimal UnitCost { get; init; }
        public string Status { get; init; } = string.Empty;
        public string SupplierReference { get; init; } = string.Empty;
        public string QuarantineReason { get; init; } = string.Empty;
        public byte[] RowVersion { get; init; } = [];
    }
}
