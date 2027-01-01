namespace OrderPro.Modules.Engagement.Domain.Discounts;

public enum TierProductStatus
{
    Absent,
    BelowMinimum,
    Qualified,
    AboveMaximum,
    Unavailable,
    InvalidConfiguration
}

public sealed record TierProductEvaluation(
    Guid ProductId,
    bool IsRequired,
    int? MinQuantity,
    int? MaxQuantity,
    long ActualQuantity,
    long QuantityToAdd,
    long QuantityToReduce,
    TierProductStatus Status,
    IReadOnlyList<Guid> LineIds);

public enum TierConditionStatus
{
    NotConfigured,
    BelowMinimum,
    Satisfied,
    AboveMaximum,
    Unavailable
}

public sealed record TierRangeCondition(
    decimal? Minimum,
    decimal? Maximum,
    decimal Current,
    decimal Remaining,
    decimal Excess,
    TierConditionStatus Status)
{
    public bool IsSatisfied =>
        Status is TierConditionStatus.NotConfigured or TierConditionStatus.Satisfied;
}

public sealed record VolumeTierEligibility(
    Guid DiscountId,
    Guid TierId,
    int TierOrder,
    IReadOnlyList<TierProductEvaluation> ProductEvaluations,
    IReadOnlyList<Guid> PresentProductIds,
    IReadOnlyList<Guid> QualifiedProductIds,
    IReadOnlyList<Guid> QualifiedLineIds,
    IReadOnlyList<Guid> RewardLineIds,
    bool RequiredProductsSatisfied,
    TierRangeCondition QuantityCondition,
    TierRangeCondition CartonCondition,
    TierRangeCondition AmountCondition,
    TierRangeCondition DistinctProductCondition,
    TierRangeCondition MinimumCartAmountCondition,
    bool IsEligible,
    bool IsApplied,
    IReadOnlyList<string> ReasonCodes,
    VolumeTierRewardKind RewardKind,
    decimal? RewardValue,
    VolumeRewardScope RewardScope,
    long TotalQuantity,
    decimal TotalCartons,
    long TotalAmount,
    int DistinctProductCount)
{
    public IReadOnlyList<Guid> EligibleProductIds => QualifiedProductIds;
    public IReadOnlyList<Guid> EligibleLineIds => QualifiedLineIds;
    public string ReasonCode => ReasonCodes.Count == 0 ? "Eligible" : ReasonCodes[0];
    public bool ExceededMaximum =>
        ReasonCodes.Any(code => code.EndsWith("AboveMaximum", StringComparison.Ordinal));

    public VolumeCalculationBasis CalculationBasis => ResolveLegacyBasis();

    public decimal MinValue => FocusCondition.Minimum ?? 0;
    public decimal? MaxValue => FocusCondition.Maximum;
    public decimal CurrentValue => FocusCondition.Current;
    public decimal RemainingValue => FocusCondition.Remaining;
    public int? MinDistinctProducts => DistinctProductCondition.Minimum is decimal min ? (int)min : null;
    public int? MaxDistinctProducts => DistinctProductCondition.Maximum is decimal max ? (int)max : null;
    public int MissingDistinctProducts => (int)DistinctProductCondition.Remaining;
    public int ExcessDistinctProducts => (int)DistinctProductCondition.Excess;
    public bool DistinctSatisfied => DistinctProductCondition.IsSatisfied;
    public bool PurchaseSatisfied =>
        QuantityCondition.IsSatisfied && CartonCondition.IsSatisfied && AmountCondition.IsSatisfied;

    private VolumeCalculationBasis ResolveLegacyBasis()
    {
        if (CartonCondition.Status != TierConditionStatus.NotConfigured)
        {
            return VolumeCalculationBasis.Carton;
        }

        if (AmountCondition.Status != TierConditionStatus.NotConfigured)
        {
            return VolumeCalculationBasis.Amount;
        }

        if (QuantityCondition.Status != TierConditionStatus.NotConfigured)
        {
            return VolumeCalculationBasis.Unit;
        }

        return VolumeCalculationBasis.None;
    }

    private TierRangeCondition FocusCondition
    {
        get
        {
            if (QuantityCondition.Status != TierConditionStatus.NotConfigured)
            {
                return QuantityCondition;
            }

            if (CartonCondition.Status != TierConditionStatus.NotConfigured)
            {
                return CartonCondition;
            }

            if (AmountCondition.Status != TierConditionStatus.NotConfigured)
            {
                return AmountCondition;
            }

            return DistinctProductCondition;
        }
    }
}
