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

    /// <summary>
    /// Branch-keyed storefront stock. Failure stays a failure and is not mapped
    /// to out-of-stock. Default wraps the legacy product-id map for fakes.
    /// </summary>
    async Task<Result<IReadOnlyDictionary<InventoryAvailabilityKey, bool>>> GetPositiveStockMapResultAsync(
        Guid storeId,
        IReadOnlyList<InventoryBranchProductScope> branchProducts,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyDictionary<Guid, bool> legacy =
            await GetPositiveStockMapAsync(storeId, branchProducts, cancellationToken);
        var map = new Dictionary<InventoryAvailabilityKey, bool>();
        foreach (InventoryBranchProductScope scope in branchProducts ?? [])
        {
            foreach (Guid productId in scope.ProductIds ?? [])
            {
                map[new InventoryAvailabilityKey(productId, scope.VendorBranchId)] =
                    legacy.GetValueOrDefault(productId);
            }
        }

        return map;
    }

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
        var failures = new Dictionary<InventoryAvailabilityKey, Error>();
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
                failures[key] = result.Error;
            }
        }

        return new InventoryAvailabilityLookup(quantities, failed) { BatchCount = batchCount, Failures = failures };
    }
}
