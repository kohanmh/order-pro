using OrderPro.BuildingBlocks.Domain;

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

    /// <summary>Original lookup errors. Missing entries are service failures, not zero stock.</summary>
    public IReadOnlyDictionary<InventoryAvailabilityKey, Error> Failures { get; init; } =
        new Dictionary<InventoryAvailabilityKey, Error>();

    public Result<decimal> QuantityOrFailure(InventoryAvailabilityKey key, Error fallback)
    {
        if (Failures.TryGetValue(key, out Error? error))
        {
            return Result.Failure<decimal>(error);
        }

        if (FailedKeys.Contains(key) || !Quantities.TryGetValue(key, out decimal quantity))
        {
            return Result.Failure<decimal>(fallback);
        }

        return quantity;
    }

    public static InventoryAvailabilityLookup Empty { get; } =
        new(new Dictionary<InventoryAvailabilityKey, decimal>(), new HashSet<InventoryAvailabilityKey>());
}
