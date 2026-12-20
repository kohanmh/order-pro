using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Inventory.PublicApi;

public sealed record InventoryBranchProductScope(
    Guid VendorBranchId,
    IReadOnlyList<Guid> ProductIds)
{
    public IReadOnlyDictionary<Guid, int>? MinimumQuantities { get; init; }
}

public interface IInventoryApi
{
    Task<Result<decimal>> GetAvailableQuantityAsync(
        Guid productId,
        Guid storeId,
        Guid? vendorBranchId = null,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    Task<IReadOnlyDictionary<Guid, bool>> GetPositiveStockMapAsync(
        Guid storeId,
        IReadOnlyList<InventoryBranchProductScope> branchProducts,
        CancellationToken cancellationToken = default);

    Task<Result<IReadOnlyDictionary<Guid, decimal>>> GetAvailableQuantitiesAsync(
        Guid storeId,
        Guid branchId,
        IReadOnlyList<Guid> productIds,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    /// <summary>
    /// Bulk availability for distinct product/branch keys. Default walks the
    /// single-item API so existing fakes keep working. Production overrides
    /// with batched reads. Lookup failures stay in <see cref="InventoryAvailabilityLookup.FailedKeys"/>.
    /// </summary>
    async Task<InventoryAvailabilityLookup> LookupAvailableQuantitiesAsync(
        Guid storeId,
        IReadOnlyCollection<InventoryAvailabilityKey> keys,
        CancellationToken cancellationToken = default)
    {
        var quantities = new Dictionary<InventoryAvailabilityKey, decimal>();
        var failed = new HashSet<InventoryAvailabilityKey>();
        int batchCount = 0;
        foreach (InventoryAvailabilityKey key in keys.Distinct())
        {
            if (key.ProductId == Guid.Empty || key.VendorBranchId == Guid.Empty)
            {
                failed.Add(key);
                continue;
            }

            batchCount++;
            Result<decimal> result = await GetAvailableQuantityAsync(
                key.ProductId,
                storeId,
                key.VendorBranchId,
                cancellationToken);
            if (result.IsSuccess)
            {
                quantities[key] = result.Value;
            }
            else
            {
                failed.Add(key);
            }
        }

        return new InventoryAvailabilityLookup(quantities, failed) { BatchCount = batchCount };
    }
}
