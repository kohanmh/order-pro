namespace OrderPro.Modules.Engagement.Domain.Discounts;

public sealed record VolumeGiftItemSnapshot(Guid ProductId, int Quantity, string Unit);

public sealed record VolumeGiftOptionSnapshot(Guid OptionId, IReadOnlyList<VolumeGiftItemSnapshot> Items);

/// <summary>
/// Qualified volume tier. Money rewards are also allocated on the quote.
/// A gift decision does not apply a lower tier when every option is unavailable.
/// </summary>
public sealed record VolumeRewardDecision(
    Guid DiscountId,
    Guid? VendorId,
    Guid TierId,
    string Basis,
    string RewardKind,
    decimal? Percent,
    long? FixedAmountMinorUnits,
    IReadOnlyList<VolumeGiftOptionSnapshot> GiftOptions,
    string Name = "",
    decimal? TierMinimum = null,
    int TierOrder = 0,
    int? MinDistinctProducts = null,
    int? MaxDistinctProducts = null,
    int ActualDistinctProducts = 0);
