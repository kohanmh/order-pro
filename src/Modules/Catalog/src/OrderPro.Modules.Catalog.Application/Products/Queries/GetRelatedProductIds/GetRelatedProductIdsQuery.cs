using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetRelatedProductIds;

public sealed record GetRelatedProductIdsQuery(
    Guid ProductId,
    Guid CustomerId,
    Guid StoreId,
    Guid UserId,
    int Limit = 10) : IQuery<IReadOnlyList<Guid>>;
