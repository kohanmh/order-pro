namespace OrderPro.Modules.Ordering.Application.Orders.Queries.GetOrder;

internal sealed record OrderLineRow(
    Guid Id,
    Guid OrderId,
    Guid ProductId,
    Guid VendorProductId,
    Guid PriceId,
    int Quantity,
    long UnitPriceMinorUnits,
    string Currency,
    DateTime PricedAtUtc,
    DateTime PriceValidFromUtc,
    DateTime? PriceValidUntilUtc,
    string ProductNameSnapshot,
    string ProductSkuSnapshot,
    string UnitSnapshot,
    string VendorNameSnapshot,
    long DiscountMinorUnits,
    decimal TaxPercent,
    long TaxMinorUnits,
    string PricingSource,
    string PricingReference);
