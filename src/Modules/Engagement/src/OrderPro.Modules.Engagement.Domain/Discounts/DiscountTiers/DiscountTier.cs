using System.Numerics;
using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.Domain.Discounts.DiscountTiers;

public sealed class DiscountTier : Entity
{
    private readonly List<DiscountTierGiftOption> _giftOptions = [];
    private readonly List<DiscountTierProduct> _products = [];

    private DiscountTier()
    {
    }

    private DiscountTier(
        Guid id,
        Guid discountId,
        decimal? thresholdFrom,
        decimal? thresholdTo,
        VolumeTierRewardKind rewardKind,
        decimal? percent,
        decimal? fixedAmount,
        int tierOrder,
        VolumeCalculationBasis calculationBasis,
        int? minDistinctProducts,
        int? maxDistinctProducts) : base(id)
    {
        DiscountId = discountId;
        ThresholdFrom = thresholdFrom;
        ThresholdTo = thresholdTo;
        RewardKind = rewardKind;
        Percent = percent;
        FixedAmount = fixedAmount;
        TierOrder = tierOrder;
        CalculationBasis = calculationBasis;
        MinDistinctProducts = minDistinctProducts;
        MaxDistinctProducts = maxDistinctProducts;
    }

    public Guid DiscountId { get; private set; }
    public int TierOrder { get; private set; }
    public VolumeCalculationBasis CalculationBasis { get; private set; }
    public decimal? ThresholdFrom { get; private set; }
    public decimal? ThresholdTo { get; private set; }
    public int? MinDistinctProducts { get; private set; }
    public int? MaxDistinctProducts { get; private set; }
    public VolumeTierRewardKind RewardKind { get; private set; }
    public decimal? Percent { get; private set; }
    public decimal? FixedAmount { get; private set; }
    public Discount Discount { get; private set; } = null!;
    public IReadOnlyCollection<DiscountTierGiftOption> GiftOptions => _giftOptions.AsReadOnly();
    public IReadOnlyCollection<DiscountTierProduct> Products => _products.AsReadOnly();

    public IReadOnlyCollection<Guid> ProductIds =>
        [.. _products.Select(product => product.ProductId)];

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

    public decimal EffectiveMinimum => ThresholdFrom ?? 0m;

    public bool HasPurchaseThreshold => CalculationBasis != VolumeCalculationBasis.None;

    public bool HasDistinctProductBounds =>
        MinDistinctProducts is not null || MaxDistinctProducts is not null;

    public static Result<DiscountTier> Create(
        Guid discountId,
        decimal? thresholdFrom,
        decimal? thresholdTo,
        VolumeTierRewardKind rewardKind,
        decimal? percent,
        decimal? fixedAmount,
        IReadOnlyList<DiscountTierGiftOption>? giftOptions,
        int tierOrder,
        VolumeCalculationBasis calculationBasis,
        IReadOnlyList<Guid>? productIds = null,
        int? minDistinctProducts = null,
        int? maxDistinctProducts = null)
    {
        if (discountId == Guid.Empty || tierOrder <= 0)
        {
            return Result.Failure<DiscountTier>(DiscountErrors.InvalidTier);
        }

        Result bounds = ValidateBounds(
            calculationBasis,
            thresholdFrom,
            thresholdTo,
            minDistinctProducts,
            maxDistinctProducts,
            productIds);
        if (bounds.IsFailure)
        {
            return Result.Failure<DiscountTier>(bounds.Error);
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

        if (calculationBasis is not (VolumeCalculationBasis.Unit or VolumeCalculationBasis.Carton
            or VolumeCalculationBasis.Amount or VolumeCalculationBasis.None))
        {
            return Result.Failure<DiscountTier>(DiscountErrors.InvalidQuantityUnit);
        }

        var tier = new DiscountTier(
            Guid.NewGuid(),
            discountId,
            calculationBasis == VolumeCalculationBasis.None ? null : thresholdFrom,
            calculationBasis == VolumeCalculationBasis.None ? null : thresholdTo,
            rewardKind,
            percentReward ? percent : null,
            fixedReward ? fixedAmount : null,
            tierOrder,
            calculationBasis,
            minDistinctProducts,
            maxDistinctProducts);
        if (giftReward)
        {
            foreach (DiscountTierGiftOption option in giftOptions!)
            {
                tier._giftOptions.Add(DiscountTierGiftOption.Rehydrate(
                    option.Id,
                    tier.Id,
                    option.SortOrder,
                    [.. option.Items],
                    option.Title));
            }
        }

        Result products = tier.ReplaceProducts(productIds ?? []);
        return products.IsFailure ? Result.Failure<DiscountTier>(products.Error) : tier;
    }

    public static DiscountTier Rehydrate(
        Guid id,
        Guid discountId,
        decimal? thresholdFrom,
        decimal? thresholdTo,
        VolumeTierRewardKind rewardKind,
        decimal? percent,
        decimal? fixedAmount,
        IReadOnlyList<DiscountTierGiftOption>? giftOptions = null,
        int tierOrder = 0,
        VolumeCalculationBasis calculationBasis = VolumeCalculationBasis.Unit,
        IReadOnlyList<DiscountTierProduct>? products = null,
        int? minDistinctProducts = null,
        int? maxDistinctProducts = null)
    {
        var tier = new DiscountTier(
            id,
            discountId,
            thresholdFrom,
            thresholdTo,
            rewardKind,
            percent,
            fixedAmount,
            tierOrder,
            calculationBasis,
            minDistinctProducts,
            maxDistinctProducts);
        if (giftOptions is { Count: > 0 })
        {
            tier._giftOptions.AddRange(giftOptions);
        }

        if (products is { Count: > 0 })
        {
            tier._products.AddRange(products);
        }

        return tier;
    }

    public static Result ValidateWholeNumberBasis(VolumeCalculationBasis basis, decimal from, decimal? to)
    {
        if (basis is VolumeCalculationBasis.None or VolumeCalculationBasis.Carton)
        {
            return Result.Success();
        }

        if (basis is not (VolumeCalculationBasis.Unit or VolumeCalculationBasis.Amount))
        {
            return Result.Failure(DiscountErrors.InvalidQuantityUnit);
        }

        return IsWhole(from) && (to is null || IsWhole(to.Value))
            ? Result.Success()
            : Result.Failure(DiscountErrors.InvalidTier);
    }

    public static Result ValidateBounds(
        VolumeCalculationBasis calculationBasis,
        decimal? thresholdFrom,
        decimal? thresholdTo,
        int? minDistinctProducts,
        int? maxDistinctProducts,
        IReadOnlyList<Guid>? productIds)
    {
        if (minDistinctProducts is int minDistinct && minDistinct < 1)
        {
            return Result.Failure(DiscountErrors.InvalidMinDistinctProducts);
        }

        if (maxDistinctProducts is int maxDistinct && maxDistinct < 1)
        {
            return Result.Failure(DiscountErrors.InvalidMaxDistinctProducts);
        }

        if (minDistinctProducts is int minBound
            && maxDistinctProducts is int maxBound
            && minBound > maxBound)
        {
            return Result.Failure(DiscountErrors.DistinctProductsMinExceedsMax);
        }

        int distinctProductCount = productIds is null
            ? 0
            : productIds.Where(id => id != Guid.Empty).Distinct().Count();
        if (minDistinctProducts is int required
            && distinctProductCount > 0
            && required > distinctProductCount)
        {
            return Result.Failure(DiscountErrors.MinDistinctProductsExceedTierProducts);
        }

        if (calculationBasis == VolumeCalculationBasis.None)
        {
            if (thresholdFrom is not null || thresholdTo is not null)
            {
                return Result.Failure(DiscountErrors.NoneBasisMustOmitPurchaseBounds);
            }

            if (minDistinctProducts is null && maxDistinctProducts is null)
            {
                return Result.Failure(DiscountErrors.NoneBasisRequiresDistinctBounds);
            }

            return Result.Success();
        }

        if (thresholdFrom is not decimal from
            || from <= 0
            || !FitsColumn(from)
            || thresholdTo is decimal ceiling && (ceiling < from || !FitsColumn(ceiling)))
        {
            return Result.Failure(DiscountErrors.PurchaseBoundsRequired);
        }

        return Result.Success();
    }

    public Result ReplaceProducts(IReadOnlyList<Guid> productIds)
    {
        if (productIds.Any(id => id == Guid.Empty))
        {
            return Result.Failure(DiscountErrors.InvalidTargeting);
        }

        Guid[] desired = [.. productIds.Distinct()];
        if (desired.Length != productIds.Count)
        {
            return Result.Failure(DiscountErrors.InvalidTargeting);
        }

        if (MinDistinctProducts is int required && desired.Length > 0 && required > desired.Length)
        {
            return Result.Failure(DiscountErrors.MinDistinctProductsExceedTierProducts);
        }

        _products.Clear();
        foreach (Guid productId in desired)
        {
            Result<DiscountTierProduct> created = DiscountTierProduct.Create(Id, productId);
            if (created.IsFailure)
            {
                return Result.Failure(created.Error);
            }

            _products.Add(created.Value);
        }

        return Result.Success();
    }

    public bool Covers(decimal metric) =>
        !HasPurchaseThreshold
        || ThresholdFrom is decimal from
            && metric >= from
            && (ThresholdTo is null || metric <= ThresholdTo);

    public bool Covers(VolumeTierMetric metric) =>
        !HasPurchaseThreshold
        || metric.IsValid
            && ThresholdFrom is decimal from
            && metric.CompareTo(from) >= 0
            && (ThresholdTo is null || metric.CompareTo(ThresholdTo.Value) <= 0);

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
        return !HasPurchaseThreshold
            || ThresholdFrom is decimal from
                && shareDenominator > 0
                && PositiveFractionMath.Compare(shareNumerator, shareDenominator, from) >= 0
                && (ThresholdTo is null
                    || PositiveFractionMath.Compare(shareNumerator, shareDenominator, ThresholdTo.Value) <= 0);
    }

    public bool CoversCartonPieces(int quantity, int piecesPerCarton) =>
        piecesPerCarton > 0 && QualifiesCartonShare(quantity, piecesPerCarton, 0);

    public int? FirstPiecesForMinimum(int piecesPerCarton) =>
        ThresholdFrom is decimal from
            ? PositiveFractionMath.UnitsToReachMinimum(
                BigInteger.Zero,
                BigInteger.One,
                from,
                piecesPerCarton)
            : 1;

    public void Apply(
        decimal? thresholdFrom,
        decimal? thresholdTo,
        VolumeTierRewardKind rewardKind,
        decimal? percent,
        decimal? fixedAmount,
        int tierOrder,
        VolumeCalculationBasis calculationBasis,
        int? minDistinctProducts = null,
        int? maxDistinctProducts = null)
    {
        ThresholdFrom = thresholdFrom;
        ThresholdTo = thresholdTo;
        RewardKind = rewardKind;
        Percent = percent;
        FixedAmount = fixedAmount;
        TierOrder = tierOrder;
        CalculationBasis = calculationBasis;
        MinDistinctProducts = minDistinctProducts;
        MaxDistinctProducts = maxDistinctProducts;
    }

    public bool HasSameBounds(DiscountTier other) =>
        ThresholdFrom == other.ThresholdFrom
        && ThresholdTo == other.ThresholdTo
        && MinDistinctProducts == other.MinDistinctProducts
        && MaxDistinctProducts == other.MaxDistinctProducts
        && RewardKind == other.RewardKind
        && Percent == other.Percent
        && FixedAmount == other.FixedAmount
        && Value == other.Value
        && TierOrder == other.TierOrder
        && CalculationBasis == other.CalculationBasis;

    private static bool IsWhole(decimal value) => value == decimal.Truncate(value);

    private static bool FitsColumn(decimal value) =>
        value < 1_000_000_000_000m && decimal.Round(value, 6) == value;
}
