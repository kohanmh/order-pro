

namespace OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;

internal sealed record CartItemReadRow(
    Guid Id,
    Guid CartId,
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
    string Currency,
    DateTime PricedAtUtc,
    DateTime PriceValidFromUtc,
    DateTime? PriceValidUntilUtc,
    byte[] RowVersion);
