namespace OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartDiscountSuggestions;

public static class CartDiscountSuggestionBlockedReasons
{
    public const string Eligible = "Eligible";
    public const string InsufficientStock = "InsufficientStock";
    public const string OutOfStock = "OutOfStock";
    public const string InactiveOffer = "InactiveOffer";
    public const string InvalidVendorBranch = "InvalidVendorBranch";
    public const string InvalidPrice = "InvalidPrice";
    public const string ProductNotAllowed = "ProductNotAllowed";
    public const string InventoryUnavailable = "InventoryUnavailable";
}
