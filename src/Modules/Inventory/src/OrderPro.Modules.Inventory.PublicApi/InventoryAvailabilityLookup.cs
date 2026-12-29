namespace OrderPro.Modules.Inventory.PublicApi;

public sealed record InventoryAvailabilityKey(Guid ProductId, Guid VendorBranchId);

/// <summary>
/// Branch-scoped availability. Failed keys are lookup errors and must not be
/// treated as zero stock.
/// </summary>
public sealed record InventoryAvailabilityLookup(
    IReadOnlyDictionary<InventoryAvailabilityKey, decimal> Quantities,
    IReadOnlySet<InventoryAvailabilityKey> FailedKeys)
{
    /// <summary>Actual inventory reads performed for this lookup.</summary>
    public int BatchCount { get; init; }

    public static InventoryAvailabilityLookup Empty { get; } =
        new(new Dictionary<InventoryAvailabilityKey, decimal>(), new HashSet<InventoryAvailabilityKey>());
}
