namespace OrderPro.Modules.Ordering.Application.Carts;

public sealed record CartItemResponse(
    Guid Id,
    Guid ProductId,
    Guid VendorProductId,
    Guid VendorId,
    Guid? VendorBranchId,
    Guid PriceId,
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
