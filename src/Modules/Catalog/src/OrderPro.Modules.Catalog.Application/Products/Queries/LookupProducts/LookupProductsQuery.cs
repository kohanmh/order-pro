using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.LookupProducts;

public sealed record LookupProductsQuery(IReadOnlyCollection<Guid> ProductIds)
    : IQuery<IReadOnlyList<ProductLookupResponse>>;