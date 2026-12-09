using System.Numerics;
using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.Domain.Discounts.DiscountTiers;

public sealed class DiscountTier : Entity
{
    private readonly List<DiscountTierGiftOption> _giftOptions = [];

    private DiscountTier()
    {
    }

    private DiscountTier(
        Guid id,
        Guid discountId,
        decimal thresholdFrom,
        decimal? thresholdTo,
        VolumeTierRewardKind rewardKind,
        decimal? percent,
        decimal? fixedAmount) : base(id)
    {
        DiscountId = discountId;
        ThresholdFrom = thresholdFrom;
        ThresholdTo = thresholdTo;
        RewardKind = rewardKind;
        Percent = percent;
        FixedAmount = fixedAmount;
    }

    public Guid DiscountId { get; private set; }
    public decimal ThresholdFrom { get; private set; }
    public decimal? ThresholdTo { get; private set; }
    public VolumeTierRewardKind RewardKind { get; private set; }
    public decimal? Percent { get; private set; }
    public decimal? FixedAmount { get; private set; }
    public Discount Discount { get; private set; } = null!;
    public IReadOnlyCollection<DiscountTierGiftOption> GiftOptions => _giftOptions.AsReadOnly();

    /// <summary>Single lower bound. Kept so existing ladder readers stay on one threshold pair.</summary>
    public decimal? MinQuantity => ThresholdFrom;

    /// <summary>Single upper bound. Null means no ceiling.</summary>
    public decimal? MaxQuantity => ThresholdTo;

    public decimal Value => RewardKind switch
    {
        VolumeTierRewardKind.FixedAmount => FixedAmount ?? 0m,
        VolumeTierRewardKind.Percent => Percent ?? 0m,
        _ => 0m
    };

    public decimal EffectiveMinimum => ThresholdFrom;

    public static Result<DiscountTier> CreatePercent(Guid discountId, decimal from, decimal? to, decimal percent) =>
        Create(discountId, from, to, VolumeTierRewardKind.Percent, percent, null, []);

    public static Result<DiscountTier> CreateFixed(Guid discountId, decimal from, decimal? to, decimal amount) =>
        Create(discountId, from, to, VolumeTierRewardKind.FixedAmount, null, amount, []);

    public static Result<DiscountTier> CreateGift(
        Guid discountId,
        decimal from,
        decimal? to,
        IReadOnlyList<DiscountTierGiftOption> options) =>
        Create(discountId, from, to, VolumeTierRewardKind.GiftChoice, null, null, options);

    /// <summary>
    /// Compatibility factory for quantity-threshold tests. A reward above 100 is a fixed
    /// rial amount; otherwise it is a percent. Amount bounds are not stored.
    /// </summary>
    public static Result<DiscountTier> Create(
        Guid discountId,
        decimal? minQty,
        decimal? maxQty,
        decimal minAmount,
        decimal maxAmount,
        decimal value)
    {
        _ = minAmount;
        _ = maxAmount;
        if (minQty is not decimal from)
        {
            return Result.Failure<DiscountTier>(DiscountErrors.InvalidTier);
        }

        return value > 100m
            ? CreateFixed(discountId, from, maxQty, value)
            : CreatePercent(discountId, from, maxQty, value);
    }

    public static Result<DiscountTier> Create(
        Guid discountId,
        decimal thresholdFrom,
        decimal? thresholdTo,
        VolumeTierRewardKind rewardKind,
        decimal? percent,
        decimal? fixedAmount,
        IReadOnlyList<DiscountTierGiftOption>? giftOptions)
    {
        if (discountId == Guid.Empty
            || thresholdFrom <= 0
            || !FitsColumn(thresholdFrom)
            || thresholdTo is decimal ceiling && (ceiling < thresholdFrom || !FitsColumn(ceiling)))
        {
            return Result.Failure<DiscountTier>(DiscountErrors.InvalidTier);
        }

        bool percentReward = rewardKind == VolumeTierRewardKind.Percent;
        bool fixedReward = rewardKind == VolumeTierRewardKind.FixedAmount;
        bool giftReward = rewardKind == VolumeTierRewardKind.GiftChoice;
        if (!percentReward && !fixedReward && !giftReward)
        {
            return Result.Failure<DiscountTier>(DiscountErrors.InvalidTier);
        }

        if (percentReward && (percent is not > 0 or > 100 || fixedAmount is not null || giftOptions is { Count: > 0 })
            || fixedReward && (fixedAmount is not > 0 || fixedAmount != decimal.Truncate(fixedAmount.Value) || percent is not null || giftOptions is { Count: > 0 })
            || giftReward && (percent is not null || fixedAmount is not null || giftOptions is not { Count: > 0 }))
        {
            return Result.Failure<DiscountTier>(DiscountErrors.InvalidTier);
        }

        var tier = new DiscountTier(
            Guid.NewGuid(),
            discountId,
            thresholdFrom,
            thresholdTo,
            rewardKind,
            percentReward ? percent : null,
            fixedReward ? fixedAmount : null);
        if (giftReward)
        {
            foreach (DiscountTierGiftOption option in giftOptions!)
            {
                tier._giftOptions.Add(DiscountTierGiftOption.Rehydrate(
                    option.Id,
                    tier.Id,
                    option.SortOrder,
                    [.. option.Items]));
            }
        }

        return tier;
    }

    public static DiscountTier Rehydrate(
        Guid id,
        Guid discountId,
        decimal thresholdFrom,
        decimal? thresholdTo,
        VolumeTierRewardKind rewardKind,
        decimal? percent,
        decimal? fixedAmount,
        IReadOnlyList<DiscountTierGiftOption>? giftOptions = null)
    {
        var tier = new DiscountTier(id, discountId, thresholdFrom, thresholdTo, rewardKind, percent, fixedAmount);
        if (giftOptions is { Count: > 0 })
        {
            tier._giftOptions.AddRange(giftOptions);
        }

        return tier;
    }

    public static Result ValidateWholeNumberBasis(DiscountQuantityUnit unit, decimal from, decimal? to)
    {
        if (unit is not (DiscountQuantityUnit.Piece or DiscountQuantityUnit.Rial))
        {
            return Result.Success();
        }

        return IsWhole(from) && (to is null || IsWhole(to.Value))
            ? Result.Success()
            : Result.Failure(DiscountErrors.InvalidTier);
    }

    public bool Covers(decimal metric) =>
        metric >= ThresholdFrom && (ThresholdTo is null || metric <= ThresholdTo);

    public bool Qualifies(int quantity, decimal amount)
    {
        _ = amount;
        return Covers(quantity);
    }

    public bool QualifiesCarton(int quantity, int piecesPerCarton, decimal amount)
    {
        _ = amount;
        return CoversCartonPieces(quantity, piecesPerCarton);
    }

    public bool QualifiesCartonShare(BigInteger shareNumerator, BigInteger shareDenominator, decimal amount)
    {
        _ = amount;
        return shareDenominator > 0
            && PositiveFractionMath.Compare(shareNumerator, shareDenominator, ThresholdFrom) >= 0
            && (ThresholdTo is null
                || PositiveFractionMath.Compare(shareNumerator, shareDenominator, ThresholdTo.Value) <= 0);
    }

    public bool CoversCartonPieces(int quantity, int piecesPerCarton) =>
        piecesPerCarton > 0 && QualifiesCartonShare(quantity, piecesPerCarton, 0);

    public int? FirstPiecesForMinimum(int piecesPerCarton) =>
        // Exact share compare — not AwayFromZero(threshold * ppc), which can
        // return a piece count that still fails QualifiesCartonShare (e.g. 0.2 of 12 → 3, not 2).
        PositiveFractionMath.UnitsToReachMinimum(
            BigInteger.Zero,
            BigInteger.One,
            ThresholdFrom,
            piecesPerCarton);

    public void Apply(
        decimal thresholdFrom,
        decimal? thresholdTo,
        VolumeTierRewardKind rewardKind,
        decimal? percent,
        decimal? fixedAmount)
    {
        ThresholdFrom = thresholdFrom;
        ThresholdTo = thresholdTo;
        RewardKind = rewardKind;
        Percent = percent;
        FixedAmount = fixedAmount;
    }

    public bool HasSameBounds(DiscountTier other) =>
        ThresholdFrom == other.ThresholdFrom
        && ThresholdTo == other.ThresholdTo
        && RewardKind == other.RewardKind
        && Percent == other.Percent
        && FixedAmount == other.FixedAmount
        && Value == other.Value;

    private static bool IsWhole(decimal value) => value == decimal.Truncate(value);

    private static bool FitsColumn(decimal value) =>
        value < 1_000_000_000_000m && decimal.Round(value, 6) == value;
}
