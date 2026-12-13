namespace OrderPro.Modules.Catalog.Domain.WishlistItems;

public static class WishlistItemErrors
{
    public static readonly Error IdentifiersRequired =
        Error.Problem("Wishlist.IdentifiersRequired", "شناسه های کاربر و محصول الزامی هستند.");

    public static Error ProductNotFound(Guid productId) =>
        Error.NotFound("Wishlist.ProductNotFound", $"محصول با شناسه {productId} یافت نشد.");
}
