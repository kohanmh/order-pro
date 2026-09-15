using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetProductsByIds;

public sealed record GetProductsByIdsQuery(
    IReadOnlyList<Guid> ProductIds,
    Guid CustomerId,
    Guid StoreId,
    Guid UserId) : IQuery<IReadOnlyList<ProductCardResponse>>;
