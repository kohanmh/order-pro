using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.Domain.Carts;

public static class CartErrors
{
    public static readonly Error IdentifiersRequired =
        Error.Problem("Carts.IdentifiersRequired", "Cart identifiers are required");

    public static readonly Error InvalidCoupons =
        Error.Problem("Carts.InvalidCoupons", "Coupon codes are invalid");

    public static readonly Error NegativePrice =
        Error.Problem("Carts.NegativePrice", "Unit price cannot be negative");

    public static readonly Error VendorRequired =
        Error.Problem("Carts.VendorRequired", "Vendor identifier is required");

    public static readonly Error InvalidQuoteWindow =
        Error.Problem("Carts.InvalidQuoteWindow", "Quote snapshot is outside its validity window");

    public static readonly Error InvalidQuantityRules =
        Error.Problem("Carts.InvalidQuantityRules", "Quantity rules are invalid");

    public static readonly Error InvalidQuantity =
        Error.Problem("Carts.InvalidQuantity", "order_quantity_invalid");
}
