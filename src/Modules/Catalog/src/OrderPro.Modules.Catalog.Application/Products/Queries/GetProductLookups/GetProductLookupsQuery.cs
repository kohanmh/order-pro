using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetProductLookups;

public sealed record GetProductLookupsQuery(IReadOnlyCollection<Guid> ProductIds)
    : IQuery<IReadOnlyList<ProductLookupItemResponse>>;
