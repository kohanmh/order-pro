using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetPromotionCategoryProductIds;

public sealed record GetPromotionCategoryProductIdsQuery(
    IReadOnlyList<Guid> CategoryIds,
    Guid CustomerId,
    Guid StoreId,
    Guid UserId,
    IReadOnlyList<Guid>? ProductIds = null) : IQuery<IReadOnlyList<Guid>>;
