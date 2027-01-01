namespace OrderPro.Modules.Engagement.Domain.Discounts;

/// <summary>Distinct eligible ProductId count against optional tier bounds.</summary>
public sealed record DistinctProductEvaluation(
    int CurrentCount,
    int? MinimumCount,
    int? MaximumCount,
    int MissingCount,
    int ExcessCount,
    bool MinimumSatisfied,
    bool MaximumSatisfied,
    bool IsSatisfied);
