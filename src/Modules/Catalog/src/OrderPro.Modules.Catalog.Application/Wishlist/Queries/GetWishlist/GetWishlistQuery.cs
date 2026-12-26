using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

namespace OrderPro.Modules.Catalog.Application.Wishlist.Queries.GetWishlist;

public sealed record GetWishlistQuery(
    Guid UserId,
    Guid CustomerId,
    Guid StoreId,
    Guid? VisitorVendorBranchId = null,
    IReadOnlySet<Guid>? VisitorProductIds = null,
    string SearchTerm = "") : IQuery<IReadOnlyList<ProductCardResponse>>;
