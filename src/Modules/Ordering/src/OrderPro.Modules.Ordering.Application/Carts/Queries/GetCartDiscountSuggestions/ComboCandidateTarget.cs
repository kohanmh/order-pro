namespace OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartDiscountSuggestions;

internal sealed record ComboCandidateTarget(
    Guid DiscountId,
    string Name,
    IReadOnlyList<CandidateTarget> Targets,
    Guid? AlternativeKey = null);
