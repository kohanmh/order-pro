
using OrderPro.Modules.Engagement.Domain.Discounts;
namespace OrderPro.Modules.Engagement.Domain.Discounts.DiscountTiers;

public sealed class DiscountTier : Entity
{
    private DiscountTier()
    {
    }

    private DiscountTier(
        Guid id,
        Guid discountId,
        int minQuantity,
        int maxQuantity,
        decimal minAmount,
        decimal maxAmount,
        decimal value,
        long? minQuantityNumerator = null,
        long? minQuantityDenominator = null,
        long? maxQuantityNumerator = null,
        long? maxQuantityDenominator = null)
        : base(id)
    {
        DiscountId = discountId;
        MinQuantity = minQuantity;
        MaxQuantity = maxQuantity;
        MinAmount = minAmount;
        MaxAmount = maxAmount;
        Value = value;
        MinQuantityNumerator = minQuantityNumerator;
        MinQuantityDenominator = minQuantityDenominator;
        MaxQuantityNumerator = maxQuantityNumerator;
        MaxQuantityDenominator = maxQuantityDenominator;
    }

    public Guid DiscountId { get; private set; }
    public int MinQuantity { get; private set; }
    public int MaxQuantity { get; private set; }
    public decimal MinAmount { get; private set; }
    public decimal MaxAmount { get; private set; }
    public decimal Value { get; private set; }

    /// <summary>Carton-unit minimum as an exact fraction of one carton; null on piece tiers.</summary>
    public long? MinQuantityNumerator { get; private set; }
    public long? MinQuantityDenominator { get; private set; }

    /// <summary>Carton-unit maximum as an exact fraction of one carton; both null = unbounded (explicit).</summary>
    public long? MaxQuantityNumerator { get; private set; }
    public long? MaxQuantityDenominator { get; private set; }

    public Discount Discount { get; private set; } = null!;

    public FractionQuantity? MinQuantityFraction =>
        MinQuantityNumerator is { } numerator && MinQuantityDenominator is { } denominator
            ? FractionQuantity.FromNormalized(numerator, denominator)
            : null;

    public FractionQuantity? MaxQuantityFraction =>
        MaxQuantityNumerator is { } numerator && MaxQuantityDenominator is { } denominator
            ? FractionQuantity.FromNormalized(numerator, denominator)
            : null;

    /// <summary>Minimum bound as one comparable quantity (piece count or carton fraction).</summary>
    public FractionQuantity EffectiveMinimum =>
        MinQuantityFraction ?? FractionQuantity.FromInteger(MinQuantity);

    public static Result<DiscountTier> Create(
        Guid discountId,
        int minQty,
        int maxQty,
        decimal minAmount,
        decimal maxAmount,
        decimal value)
    {
        if (value <= 0
            || minQty < 0
            || maxQty < 0
            || minAmount < 0
            || maxAmount < 0
            || maxQty > 0 && maxQty < minQty
            || maxAmount > 0 && maxAmount < minAmount
            || minQty + maxQty == 0 && minAmount + maxAmount == 0)
        {
            return Result.Failure<DiscountTier>(DiscountErrors.InvalidTier);
        }

        return new DiscountTier(
            Guid.NewGuid(),
            discountId,
            minQty,
            maxQty,
            minAmount,
            maxAmount,
            value);
    }

    /// <summary>
    /// Creates a carton-unit tier. Bounds are exact fractions of one carton; a null
    /// maximum is the explicit unbounded case (piece tiers keep MaxQuantity = 0 for that).
    /// </summary>
    public static Result<DiscountTier> CreateCarton(
        Guid discountId,
        FractionQuantity? minQuantity,
        FractionQuantity? maxQuantity,
        decimal minAmount,
        decimal maxAmount,
        decimal value)
    {
        if (value <= 0
            || minAmount < 0
            || maxAmount < 0
            || maxAmount > 0 && maxAmount < minAmount
            || minQuantity is { IsZero: true } && maxQuantity is null && minAmount + maxAmount == 0
            || minQuantity is null && maxQuantity is null && minAmount + maxAmount == 0
            || minQuantity is { } min && maxQuantity is { } max && max.CompareTo(min) < 0)
        {
            return Result.Failure<DiscountTier>(DiscountErrors.InvalidTier);
        }

        FractionQuantity effectiveMin = minQuantity ?? FractionQuantity.Zero;
        return new DiscountTier(
            Guid.NewGuid(),
            discountId,
            0,
            0,
            minAmount,
            maxAmount,
            value,
            effectiveMin.Numerator,
            effectiveMin.Denominator,
            maxQuantity?.Numerator,
            maxQuantity?.Denominator);
    }

    public static DiscountTier Rehydrate(
        Guid id,
        Guid discountId,
        int minQuantity,
        int maxQuantity,
        decimal minAmount,
        decimal maxAmount,
        decimal value,
        long? minQuantityNumerator = null,
        long? minQuantityDenominator = null,
        long? maxQuantityNumerator = null,
        long? maxQuantityDenominator = null)
    {
        return new DiscountTier(
            id,
            discountId,
            minQuantity,
            maxQuantity,
            minAmount,
            maxAmount,
            value,
            minQuantityNumerator,
            minQuantityDenominator,
            maxQuantityNumerator,
            maxQuantityDenominator);
    }

    public bool Qualifies(int quantity, decimal amount) =>
        (MinQuantity == 0 || quantity >= MinQuantity)
        && (MaxQuantity == 0 || quantity <= MaxQuantity)
        && (MinAmount == 0 || amount >= MinAmount)
        && (MaxAmount == 0 || amount <= MaxAmount);

    /// <summary>
    /// Carton-unit qualification for one product: quantity pieces against this tier's
    /// fractional carton bounds using the product's real pieces-per-carton. A product
    /// without valid packaging (piecesPerCarton &lt;= 0) never qualifies.
    /// </summary>
    public bool QualifiesCarton(int quantity, int piecesPerCarton, decimal amount)
    {
        if (piecesPerCarton <= 0)
        {
            return false;
        }

        FractionQuantity min = MinQuantityFraction ?? FractionQuantity.Zero;
        return min.IsMetBy(quantity, piecesPerCarton)
            && (MaxQuantityFraction is not { } max || max.IsNotExceededBy(quantity, piecesPerCarton))
            && (MinAmount == 0 || amount >= MinAmount)
            && (MaxAmount == 0 || amount <= MaxAmount);
    }

    public bool HasSameBounds(DiscountTier other) =>
        MinQuantity == other.MinQuantity
        && MaxQuantity == other.MaxQuantity
        && MinAmount == other.MinAmount
        && MaxAmount == other.MaxAmount
        && MinQuantityNumerator == other.MinQuantityNumerator
        && MinQuantityDenominator == other.MinQuantityDenominator
        && MaxQuantityNumerator == other.MaxQuantityNumerator
        && MaxQuantityDenominator == other.MaxQuantityDenominator
        && Value == other.Value;

    public void Apply(
        int minQty,
        int maxQty,
        decimal minAmount,
        decimal maxAmount,
        decimal value,
        long? minQuantityNumerator = null,
        long? minQuantityDenominator = null,
        long? maxQuantityNumerator = null,
        long? maxQuantityDenominator = null)
    {
        MinQuantity = minQty;
        MaxQuantity = maxQty;
        MinAmount = minAmount;
        MaxAmount = maxAmount;
        Value = value;
        MinQuantityNumerator = minQuantityNumerator;
        MinQuantityDenominator = minQuantityDenominator;
        MaxQuantityNumerator = maxQuantityNumerator;
        MaxQuantityDenominator = maxQuantityDenominator;
    }
}
