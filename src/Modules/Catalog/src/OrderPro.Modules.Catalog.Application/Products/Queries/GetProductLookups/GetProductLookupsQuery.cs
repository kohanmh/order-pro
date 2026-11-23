using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetProductLookups;

public sealed record GetProductLookupsQuery(IReadOnlyCollection<Guid> ProductIds)
    : IQuery<IReadOnlyList<ProductLookupItemResponse>>;

public sealed record ProductLookupItemResponse(
    Guid Id,
    string Name,
    string Sku,
    int MinOrderQuantity,
    int MaxOrderQuantity,
    int PackSize,
    decimal BasePrice,
    decimal TaxPercent);
