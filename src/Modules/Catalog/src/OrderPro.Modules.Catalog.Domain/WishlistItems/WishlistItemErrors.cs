
namespace OrderPro.Modules.Catalog.Domain.WishlistItems;

public static class WishlistItemErrors
{
    public static readonly Error IdentifiersRequired =
        Error.Problem("Wishlist.IdentifiersRequired", "User and product identifiers are required");

    public static Error ProductNotFound(Guid productId) =>
        Error.NotFound("Wishlist.ProductNotFound", $"The product with the identifier {productId} was not found");
}
