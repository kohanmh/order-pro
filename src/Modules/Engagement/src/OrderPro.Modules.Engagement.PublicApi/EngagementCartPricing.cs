namespace OrderPro.Modules.Engagement.PublicApi;

public sealed record EngagementCartPriceLine(
    Guid ItemId,
    Guid ProductId,
    Guid? VendorId,
    int Quantity,
    long UnitPriceMinorUnits,
    int PiecesPerCarton,
    IReadOnlyList<Guid> CategoryIds,
    Guid? VendorBranchId = null,
    Guid CorrelationId = default);

public sealed record EngagementCartPricePreview(
    Guid ProductId,
    decimal DiscountPercent,
    int SuggestedQuantity,
    Guid ItemId,
    long LineDiscountAmountMinorUnits,
    long FinalPriceMinorUnits,
    decimal MaxMarginPercent,
    int Quantity = 0,
    Guid CorrelationId = default);

public sealed record EngagementCartDiscountAllocation(Guid ItemId, long AmountMinorUnits);

public sealed record EngagementAppliedCartDiscount(
    Guid DiscountId,
    string Name,
    string Code,
    long AmountMinorUnits,
    int ReservedQuantity,
    IReadOnlyList<EngagementCartDiscountAllocation> Allocations,
    decimal? AppliedTierPercent = null,
    long? AppliedTierFixedAmountMinorUnits = null);

public sealed record EngagementVolumeGiftItem(Guid ProductId, int Quantity, string Unit);

public sealed record EngagementVolumeGiftOption(Guid OptionId, IReadOnlyList<EngagementVolumeGiftItem> Items);

public sealed record EngagementVolumeReward(
    Guid DiscountId,
    Guid? VendorId,
    Guid TierId,
    string Basis,
    string RewardKind,
    decimal? Percent,
    long? FixedAmountMinorUnits,
    IReadOnlyList<EngagementVolumeGiftOption> GiftOptions,
    string Name = "",
    decimal? TierMinimum = null,
    int TierOrder = 0,
    int? MinDistinctProducts = null,
    int? MaxDistinctProducts = null,
    int ActualDistinctProducts = 0);

public sealed record EngagementCartQuote(
    long SubtotalMinorUnits,
    long DiscountMinorUnits,
    long TotalMinorUnits,
    IReadOnlyList<EngagementAppliedCartDiscount> Applied)
{
    public IReadOnlyList<EngagementVolumeReward> VolumeRewards { get; init; } = [];
}

public sealed record EngagementCartPricingResult(
    bool Succeeded,
    IReadOnlyList<EngagementCartPricePreview> Previews,
    EngagementCartQuote? Quote);
