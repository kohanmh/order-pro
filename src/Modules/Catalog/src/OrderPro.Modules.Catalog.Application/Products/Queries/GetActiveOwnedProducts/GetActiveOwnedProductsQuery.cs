namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetActiveOwnedProducts;

public sealed record GetActiveOwnedProductsQuery(IReadOnlyCollection<Guid> VendorIds)
    : IQuery<IReadOnlyList<OwnedProductResponse>>;
