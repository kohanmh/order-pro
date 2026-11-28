namespace OrderPro.Modules.Engagement.Application.Promotions.Queries.GetAmazingProductCandidates;

public sealed record AmazingProductCandidatesResponse(
    IReadOnlyList<Guid> ProductIds,
    IReadOnlyList<AmazingComboCandidateResponse> ComboCandidates);

public sealed record AmazingComboCandidateResponse(
    Guid DiscountId,
    string Name,
    IReadOnlyList<AmazingComboProductResponse> Products);

public sealed record AmazingComboProductResponse(Guid ProductId, int Quantity);