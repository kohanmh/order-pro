using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetPromotionStoreProductIds;

public sealed record GetPromotionStoreProductIdsQuery(
    Guid CustomerId,
    Guid StoreId,
    Guid UserId) : IQuery<IReadOnlyList<Guid>>;
