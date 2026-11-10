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

    public static Error NotFound(Guid cartId) =>
        Error.NotFound("Carts.NotFound", $"The cart with the identifier {cartId} was not found");

    public static readonly Error ItemNotFound =
        Error.NotFound("Carts.ItemNotFound", "Cart item was not found");

    public static readonly Error ConcurrencyConflict =
        Error.Conflict("Carts.ConcurrencyConflict", "Cart changed since it was loaded");

    public static readonly Error Conflict =
        Error.Conflict("Carts.Conflict", "Cart could not be saved");

    public static readonly Error Empty =
        Error.Problem("Carts.Empty", "cart_is_empty");

    public static readonly Error OfferSnapshotIncomplete =
        Error.Problem("Carts.OfferSnapshotIncomplete", "cart_offer_snapshot_incomplete");

    public static readonly Error PriceExpired =
        Error.Problem("Carts.PriceExpired", "cart_price_expired");

    public static readonly Error CartCurrencyMismatch =
        Error.Problem("Carts.CurrencyMismatch", "cart_currency_mismatch");

    public static readonly Error PriceChanged =
        Error.Problem("Carts.PriceChanged", "cart_price_changed");

    public static readonly Error VendorChanged =
        Error.Problem("Carts.VendorChanged", "offer_vendor_changed");

    public static readonly Error UnsupportedCurrency =
        Error.Problem("Carts.UnsupportedCurrency", "unsupported_cart_currency");

    public static readonly Error AmountNotRepresentable =
        Error.Problem("Carts.AmountNotRepresentable", "pricing_amount_not_representable");

    public static readonly Error VendorBranchRequired =
        Error.Problem("Carts.VendorBranchRequired", "Vendor branch is invalid.");

    public static readonly Error VendorBranchInactive =
        Error.Problem("Carts.VendorBranchInactive", "شعبه فعال نیست - لطفا با مدیریت تماس بگیرید");

    public static readonly Error OutOfStock =
        Error.Problem("Carts.OutOfStock", "موجودی نداریم");

    public static readonly Error InsufficientStock =
        Error.Problem("Inventory.InsufficientStock", "Available stock is less than the requested quantity");

    public static readonly Error InventoryForbidden =
        Error.Forbidden("Inventory.Forbidden", "Customer is not allowed to read inventory availability");

    public static readonly Error InventoryUnavailable =
        Error.Problem("Inventory.Unavailable", "Inventory availability could not be loaded");

    public static readonly Error OfferUnavailable =
        Error.Problem("Carts.OfferUnavailable", "offer_unavailable");
}
