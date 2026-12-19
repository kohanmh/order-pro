using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.GetPromotions;

namespace OrderPro.Modules.Engagement.Application.Promotions.Queries.GetProductSchemes;

public sealed record GetProductSchemesQuery(
    Guid ProductId,
    IReadOnlyList<Guid> CategoryIds,
    int Quantity,
    int PiecesPerCarton,
    Guid? CustomerId,
    IReadOnlyList<Guid> CustomerCategoryIds,
    IReadOnlyList<Guid> StoreCategoryIds,
    long CartSubtotalMinorUnits,
    IReadOnlyList<Guid> CartProductIds,
    IReadOnlyList<int> CartProductQuantities,
    IReadOnlyList<int> CartProductPiecesPerCarton,
    Guid UserId = default,
    Guid? StoreId = null,
    Guid? CartId = null) : IQuery<IReadOnlyList<PromotionDiscoveryResponse>>;
