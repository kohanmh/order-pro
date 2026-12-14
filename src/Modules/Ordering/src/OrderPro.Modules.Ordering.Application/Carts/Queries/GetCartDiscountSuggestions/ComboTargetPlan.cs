namespace OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartDiscountSuggestions;

internal sealed record ComboTargetPlan(
    Guid DiscountId,
    string Name,
    IReadOnlyList<CandidateTargetPlan> Targets,
    Guid? AlternativeKey = null);
