using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetPermittedProductIds;

public sealed record GetPermittedProductIdsQuery(
    IReadOnlyList<Guid> ProductIds,
    Guid UserId) : IQuery<IReadOnlyList<Guid>>;
