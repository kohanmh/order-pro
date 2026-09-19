namespace OrderPro.Modules.Ordering.Application.Orders.Queries.GetOrders;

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
    string VendorName,
    long DiscountMinorUnits,
    decimal TaxPercent,
    long TaxMinorUnits,
    long TotalMinorUnits);
