namespace OrderPro.Modules.Ordering.PublicApi;

/// <summary>
/// Cart quantities without Engagement repricing. Progress reads this snapshot
/// so scheme discovery does not recurse through GetCart pricing.
/// </summary>
public sealed record PromotionCartQuantitySnapshot(
    Guid? CartId,
    IReadOnlyList<PromotionCartQuantityLine> Lines);

public sealed record PromotionCartQuantityLine(
    Guid ProductId,
    Guid? VendorId,
    int Quantity,
    long UnitPriceMinorUnits);
