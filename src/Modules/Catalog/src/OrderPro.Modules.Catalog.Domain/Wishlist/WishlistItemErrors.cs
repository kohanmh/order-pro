using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Catalog.Domain.Wishlist;

public static class WishlistItemErrors
{
    public static readonly Error IdentifiersRequired =
        Error.Problem("Wishlist.IdentifiersRequired", "User and product identifiers are required");
}
