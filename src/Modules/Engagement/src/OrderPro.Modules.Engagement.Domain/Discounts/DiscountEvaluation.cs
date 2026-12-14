namespace OrderPro.Modules.Engagement.Domain.Discounts;

public sealed record DiscountEvaluation(
    long SubtotalMinorUnits,
    long DiscountMinorUnits,
    long TotalMinorUnits,
    IReadOnlyList<AppliedDiscount> Applied)
{
    public IReadOnlyList<VolumeRewardDecision> VolumeRewards { get; init; } = [];
}
