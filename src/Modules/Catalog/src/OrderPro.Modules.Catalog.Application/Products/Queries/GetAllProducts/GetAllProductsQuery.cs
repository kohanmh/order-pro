using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetAllProducts;

public sealed record GetAllProductsQuery()
    : IQuery<IReadOnlyList<ProductLookupResponse>>;
