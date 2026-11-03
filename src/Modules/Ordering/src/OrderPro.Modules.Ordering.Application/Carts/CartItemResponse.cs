namespace OrderPro.Modules.Ordering.Application.Carts;

public sealed record CartProductRef(Guid Id, string Name);

public sealed record CartPriceRef(
    Guid Id,
    long Price,
    decimal BasePrice = 0,
    decimal DiscountPrice = 0,
    decimal FinalPrice = 0,
    decimal MaxMarginPercent = 0,
    decimal CurrentMarginPercent = 0);

public sealed record CartItemResponse(
    Guid Id,
    CartProductRef Product,
    Guid VendorProductId,
    CartPriceRef Price,
    int Quantity,
    int ProductMinimumQuantity,
    int ProductMaximumQuantity,
    int PackSize,
    int OfferMinimumQuantity,
    long UnitPriceMinorUnits,
    long TotalMinorUnits,
    string Currency,
    DateTime PricedAtUtc,
    DateTime PriceValidFromUtc,
    DateTime? PriceValidUntilUtc,
    string RowVersion);
