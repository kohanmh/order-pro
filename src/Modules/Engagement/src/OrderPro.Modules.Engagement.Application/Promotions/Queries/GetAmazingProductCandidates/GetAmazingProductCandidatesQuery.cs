using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Engagement.Application.Promotions.Queries.GetAmazingProductCandidates;

public sealed record GetAmazingProductCandidatesQuery(
    Guid CustomerId,
    IReadOnlyList<Guid> CustomerCategoryIds,
    IReadOnlyList<Guid> StoreCategoryIds,
    IReadOnlyList<string>? CouponCodes = null) : IQuery<AmazingProductCandidatesResponse>;

public sealed record AmazingProductCandidatesResponse(
    IReadOnlyList<Guid> ProductIds,
    IReadOnlyList<AmazingComboCandidateResponse> ComboCandidates);

public sealed record AmazingComboCandidateResponse(
    Guid DiscountId,
    string Name,
    IReadOnlyList<AmazingComboProductResponse> Products);

public sealed record AmazingComboProductResponse(Guid ProductId, int Quantity);
