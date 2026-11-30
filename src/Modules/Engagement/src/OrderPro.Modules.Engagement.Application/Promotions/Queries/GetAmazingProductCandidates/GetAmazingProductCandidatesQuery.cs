using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Engagement.Application.Promotions.Queries.GetAmazingProductCandidates;

public sealed record GetAmazingProductCandidatesQuery(
    Guid CustomerId,
    IReadOnlyList<Guid> CustomerCategoryIds,
    IReadOnlyList<Guid> StoreCategoryIds,
    IReadOnlyList<string>? CouponCodes = null,
    Guid? StoreId = null) : IQuery<AmazingProductCandidatesResponse>;

