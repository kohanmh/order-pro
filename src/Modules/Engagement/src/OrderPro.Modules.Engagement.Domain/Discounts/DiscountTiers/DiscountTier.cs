using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.Domain.Discounts.DiscountTiers;

public sealed class DiscountTier : Entity<Guid>
{
    private readonly List<DiscountTierGiftOption> _giftOptions = [];
    private readonly List<DiscountTierProduct> _products = [];

    private DiscountTier()
    {
    }

    private DiscountTier(
        Guid id,
        Guid discountId,
        int tierOrder,
        int? minQuantity,
        int? maxQuantity,
        decimal? minCartons,
        decimal? maxCartons,
        long? minAmount,
        long? maxAmount,
        int? minDistinctProducts,
        int? maxDistinctProducts,
        VolumeTierRewardKind rewardKind,
        decimal? percent,
        decimal? fixedAmount,
        VolumeRewardScope rewardScope) : base(id)
    {
        DiscountId = discountId;
        TierOrder = tierOrder;
        MinQuantity = minQuantity;
        MaxQuantity = maxQuantity;
        MinCartons = minCartons;
        MaxCartons = maxCartons;
        MinAmount = minAmount;
        MaxAmount = maxAmount;
        MinDistinctProducts = minDistinctProducts;
        MaxDistinctProducts = maxDistinctProducts;
        RewardKind = rewardKind;
        Percent = percent;
        FixedAmount = fixedAmount;
        RewardScope = rewardScope;
    }

    public Guid DiscountId { get; private set; }
    public int TierOrder { get; private set; }
    public int? MinQuantity { get; private set; }
    public int? MaxQuantity { get; private set; }
    public decimal? MinCartons { get; private set; }
    public decimal? MaxCartons { get; private set; }
    public long? MinAmount { get; private set; }
    public long? MaxAmount { get; private set; }
    public int? MinDistinctProducts { get; private set; }
    public int? MaxDistinctProducts { get; private set; }
    public VolumeTierRewardKind RewardKind { get; private set; }
    public decimal? Percent { get; private set; }
    public decimal? FixedAmount { get; private set; }
    public VolumeRewardScope RewardScope { get; private set; }
    public Discount Discount { get; private set; } = null!;
    public IReadOnlyCollection<DiscountTierGiftOption> GiftOptions => _giftOptions.AsReadOnly();
    public IReadOnlyCollection<DiscountTierProduct> Products => _products.AsReadOnly();

    public IReadOnlyCollection<Guid> ProductIds =>
        [.. _products.Select(product => product.ProductId)];

    public decimal Value => RewardKind switch
    {
        VolumeTierRewardKind.FixedAmount => FixedAmount ?? 0m,
        VolumeTierRewardKind.Percent => Percent ?? 0m,
        _ => 0m
    };

    public bool HasQuantityCondition => MinQuantity is not null || MaxQuantity is not null;
    public bool HasCartonCondition => MinCartons is not null || MaxCartons is not null;
    public bool HasAmountCondition => MinAmount is not null || MaxAmount is not null;
    public bool HasDistinctProductBounds =>
        MinDistinctProducts is not null || MaxDistinctProducts is not null;

    public bool HasTierLevelCondition =>
        HasQuantityCondition || HasCartonCondition || HasAmountCondition || HasDistinctProductBounds;

    public int? FirstPiecesForMinimum(int piecesPerCarton)
    {
        if (MinCartons is not decimal minimum || piecesPerCarton <= 0)
        {
            return null;
        }

        return PositiveFractionMath.UnitsToReachMinimum(
            System.Numerics.BigInteger.Zero,
            System.Numerics.BigInteger.One,
            minimum,
            piecesPerCarton);
    }

    public static Result<DiscountTier> Create(
        Guid discountId,
        int tierOrder,
        VolumeTierRewardKind rewardKind,
        decimal? percent,
        decimal? fixedAmount,
        IReadOnlyList<DiscountTierGiftOption>? giftOptions,
        IReadOnlyList<DiscountTierProductCondition>? products,
        int? minQuantity = null,
        int? maxQuantity = null,
        decimal? minCartons = null,
        decimal? maxCartons = null,
        long? minAmount = null,
        long? maxAmount = null,
        int? minDistinctProducts = null,
        int? maxDistinctProducts = null,
        VolumeRewardScope rewardScope = VolumeRewardScope.QualifiedProducts)
    {
        if (discountId == Guid.Empty || tierOrder <= 0)
        {
            return Result.Failure<DiscountTier>(DiscountErrors.InvalidTier);
        }

        Result bounds = ValidateBounds(
            minQuantity,
            maxQuantity,
            minCartons,
            maxCartons,
            minAmount,
            maxAmount,
            minDistinctProducts,
            maxDistinctProducts,
            products);
        if (bounds.IsFailure)
        {
            return Result.Failure<DiscountTier>(bounds.Error);
        }

        Result reward = ValidateReward(rewardKind, percent, fixedAmount, giftOptions);
        if (reward.IsFailure)
        {
            return Result.Failure<DiscountTier>(reward.Error);
        }

        if (!Enum.IsDefined(rewardScope))
        {
            return Result.Failure<DiscountTier>(DiscountErrors.InvalidTier);
        }

        var tier = new DiscountTier(
            Guid.NewGuid(),
            discountId,
            tierOrder,
            minQuantity,
            maxQuantity,
            minCartons,
            maxCartons,
            minAmount,
            maxAmount,
            minDistinctProducts,
            maxDistinctProducts,
            rewardKind,
            rewardKind == VolumeTierRewardKind.Percent ? percent : null,
            rewardKind == VolumeTierRewardKind.FixedAmount ? fixedAmount : null,
            rewardScope);
        if (rewardKind == VolumeTierRewardKind.GiftChoice)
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

        Result replaced = tier.ReplaceProducts(products ?? []);
        return replaced.IsFailure ? Result.Failure<DiscountTier>(replaced.Error) : tier;
    }

    public static DiscountTier Rehydrate(
        Guid id,
        Guid discountId,
        int tierOrder,
        VolumeTierRewardKind rewardKind,
        decimal? percent,
        decimal? fixedAmount,
        IReadOnlyList<DiscountTierGiftOption>? giftOptions = null,
        IReadOnlyList<DiscountTierProduct>? products = null,
        int? minQuantity = null,
        int? maxQuantity = null,
        decimal? minCartons = null,
        decimal? maxCartons = null,
        long? minAmount = null,
        long? maxAmount = null,
        int? minDistinctProducts = null,
        int? maxDistinctProducts = null,
        VolumeRewardScope rewardScope = VolumeRewardScope.QualifiedProducts)
    {
        var tier = new DiscountTier(
            id,
            discountId,
            tierOrder,
            minQuantity,
            maxQuantity,
            minCartons,
            maxCartons,
            minAmount,
            maxAmount,
            minDistinctProducts,
            maxDistinctProducts,
            rewardKind,
            percent,
            fixedAmount,
            rewardScope);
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

    public static Result ValidateBounds(
        int? minQuantity,
        int? maxQuantity,
        decimal? minCartons,
        decimal? maxCartons,
        long? minAmount,
        long? maxAmount,
        int? minDistinctProducts,
        int? maxDistinctProducts,
        IReadOnlyList<DiscountTierProductCondition>? products)
    {
        Result quantity = ValidatePositiveRange(minQuantity, maxQuantity);
        if (quantity.IsFailure)
        {
            return quantity;
        }

        Result cartons = ValidateCartonRange(minCartons, maxCartons);
        if (cartons.IsFailure)
        {
            return cartons;
        }

        Result amount = ValidatePositiveRange(minAmount, maxAmount);
        if (amount.IsFailure)
        {
            return amount;
        }

        Result distinct = ValidatePositiveRange(minDistinctProducts, maxDistinctProducts);
        if (distinct.IsFailure)
        {
            return distinct.Error == DiscountErrors.InvalidTier
                ? Result.Failure(DiscountErrors.DistinctProductsMinExceedsMax)
                : distinct;
        }

        DiscountTierProductCondition[] rows = [.. products ?? []];
        if (rows.Length == 0 || rows.Any(item => item.ProductId == Guid.Empty))
        {
            return Result.Failure(DiscountErrors.InvalidTargeting);
        }

        if (rows.Select(item => item.ProductId).Distinct().Count() != rows.Length)
        {
            return Result.Failure(DiscountErrors.DuplicateTierProduct);
        }

        foreach (DiscountTierProductCondition row in rows)
        {
            Result productBounds = DiscountTierProduct.ValidateBounds(row.MinQuantity, row.MaxQuantity);
            if (productBounds.IsFailure)
            {
                return productBounds;
            }
        }

        int productCount = rows.Length;
        if (minDistinctProducts is int minDistinct && minDistinct > productCount
            || maxDistinctProducts is int maxDistinct && maxDistinct > productCount)
        {
            return Result.Failure(DiscountErrors.DistinctBoundExceedsTierProducts);
        }

        int requiredCount = rows.Count(item => item.IsRequired);
        if (maxDistinctProducts is int allowedDistinct && requiredCount > allowedDistinct)
        {
            return Result.Failure(DiscountErrors.RequiredProductsExceedMaxDistinct);
        }

        long requiredMinimums = 0;
        foreach (DiscountTierProductCondition row in rows.Where(item => item.IsRequired))
        {
            requiredMinimums = checked(requiredMinimums + (row.MinQuantity ?? 1));
        }

        if (maxQuantity is int tierMaxQuantity && requiredMinimums > tierMaxQuantity)
        {
            return Result.Failure(DiscountErrors.RequiredProductMinimumsExceedTierQuantity);
        }

        if (minQuantity is int tierMinQuantity
            && rows.All(item => item.MaxQuantity is not null)
            && rows.Sum(item => (long)item.MaxQuantity!.Value) < tierMinQuantity)
        {
            return Result.Failure(DiscountErrors.ProductCeilingsBelowTierMinimum);
        }

        bool tierCondition = minQuantity is not null
            || maxQuantity is not null
            || minCartons is not null
            || maxCartons is not null
            || minAmount is not null
            || maxAmount is not null
            || minDistinctProducts is not null
            || maxDistinctProducts is not null;
        bool productCondition = rows.Any(item =>
            item.IsRequired || item.MinQuantity is not null || item.MaxQuantity is not null);
        return tierCondition || productCondition
            ? Result.Success()
            : Result.Failure(DiscountErrors.TierRequiresEffectiveCondition);
    }

    public Result ReplaceProducts(IReadOnlyList<DiscountTierProductCondition> products)
    {
        Result bounds = ValidateBounds(
            MinQuantity,
            MaxQuantity,
            MinCartons,
            MaxCartons,
            MinAmount,
            MaxAmount,
            MinDistinctProducts,
            MaxDistinctProducts,
            products);
        if (bounds.IsFailure)
        {
            return bounds;
        }

        _products.Clear();
        foreach (DiscountTierProductCondition condition in products)
        {
            Result<DiscountTierProduct> created = DiscountTierProduct.Create(
                Id,
                condition.ProductId,
                condition.MinQuantity,
                condition.MaxQuantity,
                condition.IsRequired);
            if (created.IsFailure)
            {
                return Result.Failure(created.Error);
            }

            _products.Add(created.Value);
        }

        return Result.Success();
    }

    public Result ReplaceProducts(IReadOnlyList<Guid> productIds) =>
        ReplaceProducts([.. productIds.Select(id => new DiscountTierProductCondition(id))]);

    public void Apply(
        int tierOrder,
        int? minQuantity,
        int? maxQuantity,
        decimal? minCartons,
        decimal? maxCartons,
        long? minAmount,
        long? maxAmount,
        int? minDistinctProducts,
        int? maxDistinctProducts,
        VolumeTierRewardKind rewardKind,
        decimal? percent,
        decimal? fixedAmount,
        VolumeRewardScope rewardScope)
    {
        TierOrder = tierOrder;
        MinQuantity = minQuantity;
        MaxQuantity = maxQuantity;
        MinCartons = minCartons;
        MaxCartons = maxCartons;
        MinAmount = minAmount;
        MaxAmount = maxAmount;
        MinDistinctProducts = minDistinctProducts;
        MaxDistinctProducts = maxDistinctProducts;
        RewardKind = rewardKind;
        Percent = percent;
        FixedAmount = fixedAmount;
        RewardScope = rewardScope;
    }

    public bool HasSameBounds(DiscountTier other) =>
        MinQuantity == other.MinQuantity
        && MaxQuantity == other.MaxQuantity
        && MinCartons == other.MinCartons
        && MaxCartons == other.MaxCartons
        && MinAmount == other.MinAmount
        && MaxAmount == other.MaxAmount
        && MinDistinctProducts == other.MinDistinctProducts
        && MaxDistinctProducts == other.MaxDistinctProducts
        && RewardKind == other.RewardKind
        && Percent == other.Percent
        && FixedAmount == other.FixedAmount
        && Value == other.Value
        && TierOrder == other.TierOrder
        && RewardScope == other.RewardScope;

    private static Result ValidateReward(
        VolumeTierRewardKind rewardKind,
        decimal? percent,
        decimal? fixedAmount,
        IReadOnlyList<DiscountTierGiftOption>? giftOptions)
    {
        bool percentReward = rewardKind == VolumeTierRewardKind.Percent;
        bool fixedReward = rewardKind == VolumeTierRewardKind.FixedAmount;
        bool giftReward = rewardKind == VolumeTierRewardKind.GiftChoice;
        if (!percentReward && !fixedReward && !giftReward)
        {
            return Result.Failure(DiscountErrors.InvalidTier);
        }

        if (percentReward && (percent is not > 0 or > 100 || fixedAmount is not null || giftOptions is { Count: > 0 })
            || fixedReward && (fixedAmount is not > 0 || fixedAmount != decimal.Truncate(fixedAmount.Value) || percent is not null || giftOptions is { Count: > 0 })
            || giftReward && (percent is not null || fixedAmount is not null || giftOptions is not { Count: > 0 }))
        {
            return Result.Failure(DiscountErrors.InvalidTier);
        }

        return Result.Success();
    }

    private static Result ValidatePositiveRange(int? minimum, int? maximum)
    {
        if (minimum is int min && min <= 0 || maximum is int max && max <= 0)
        {
            return Result.Failure(DiscountErrors.InvalidTier);
        }

        return minimum is int lower && maximum is int upper && lower > upper
            ? Result.Failure(DiscountErrors.InvalidTier)
            : Result.Success();
    }

    private static Result ValidatePositiveRange(long? minimum, long? maximum)
    {
        if (minimum is long min && min <= 0 || maximum is long max && max <= 0)
        {
            return Result.Failure(DiscountErrors.InvalidTier);
        }

        return minimum is long lower && maximum is long upper && lower > upper
            ? Result.Failure(DiscountErrors.InvalidTier)
            : Result.Success();
    }

    private static Result ValidateCartonRange(decimal? minimum, decimal? maximum)
    {
        if (minimum is decimal min && (min <= 0 || !FitsCarton(min))
            || maximum is decimal max && (max <= 0 || !FitsCarton(max)))
        {
            return minimum is decimal rawMin && rawMin > 0 && !FitsCarton(rawMin)
                || maximum is decimal rawMax && rawMax > 0 && !FitsCarton(rawMax)
                ? Result.Failure(DiscountErrors.InvalidCartonPrecision)
                : Result.Failure(DiscountErrors.InvalidTier);
        }

        return minimum is decimal lower && maximum is decimal upper && lower > upper
            ? Result.Failure(DiscountErrors.InvalidTier)
            : Result.Success();
    }

    private static bool FitsCarton(decimal value) =>
        value < 1_000_000_000_000m && decimal.Round(value, 6) == value;
}
