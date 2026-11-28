

namespace OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;

public sealed record CartProductRef(
    Guid Id,
    string Name,
    string Unit = "",
    string DisplayUnit = "");

public sealed record CartPriceRef(
    Guid Id,
    long Price,
    decimal BasePrice = 0,
    decimal DiscountPrice = 0,
    decimal FinalPrice = 0,
    decimal MaxMarginPercent = 0,
    decimal CurrentMarginPercent = 0,
    decimal TotalAmount = 0);

public sealed record CartLineAppliedDiscountResponse(
    Guid DiscountId,
    string Name,
    string Code,
    decimal Percent,
    long AmountMinorUnits);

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
    string RowVersion,
    IReadOnlyList<CartLineAppliedDiscountResponse>? AppliedDiscounts = null);
