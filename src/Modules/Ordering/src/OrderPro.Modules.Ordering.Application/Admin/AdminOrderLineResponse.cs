namespace OrderPro.Modules.Ordering.Application.Admin;

public sealed record AdminOrderLineResponse(
    Guid Id,
    Guid VendorProductId,
    Guid PriceId,
    AdminOrderProductRef Product,
    int Quantity,
    long UnitPriceMinorUnits,
    long UnitCostMinorUnits,
    long DiscountMinorUnits,
    decimal TaxPercent,
    long TaxMinorUnits,
    string Currency,
    string PricingSource,
    string PricingReference,
    DateTime PricedAtUtc,
    DateTime PriceValidFromUtc,
    DateTime? PriceValidUntilUtc,
    int FulfilledQuantity,
    int BackorderedQuantity,
    int DamagedQuantity);
