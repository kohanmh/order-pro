namespace OrderPro.Modules.Ordering.Application.Orders.Queries.GetOrder;

public sealed record OrderLineResponse(
    Guid Id,
    Guid ProductId,
    Guid VendorProductId,
    Guid PriceId,
    int Quantity,
    long UnitPriceMinorUnits,
    string Currency,
    DateTime PricedAtUtc,
    DateTime PriceValidFromUtc,
    DateTime? PriceValidUntilUtc,
    string ProductName,
    string ProductSku,
    string Unit,
    string DisplayUnit,
    string VendorName,
    long DiscountMinorUnits,
    decimal TaxPercent,
    long TaxMinorUnits,
    long TotalMinorUnits,
    bool IsVolumeGift = false,
    string? GiftReference = null);
