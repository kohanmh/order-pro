using System.Numerics;

namespace OrderPro.Modules.Engagement.Domain.Discounts.DiscountTiers;

public sealed class DiscountTier : Entity
{
    private DiscountTier() { }

    private DiscountTier(Guid id, Guid discountId, decimal? minQuantity, decimal? maxQuantity,
        decimal minAmount, decimal maxAmount, decimal value) : base(id)
    {
        DiscountId = discountId;
        MinQuantity = minQuantity;
        MaxQuantity = maxQuantity;
        MinAmount = minAmount;
        MaxAmount = maxAmount;
        Value = value;
    }

    public Guid DiscountId { get; private set; }
    public decimal? MinQuantity { get; private set; }
    public decimal? MaxQuantity { get; private set; }
    public decimal MinAmount { get; private set; }
    public decimal MaxAmount { get; private set; }
    public decimal Value { get; private set; }
    public Discount Discount { get; private set; } = null!;

    public decimal EffectiveMinimum => MinQuantity ?? 0m;

    public static Result<DiscountTier> Create(Guid discountId, decimal? minQty, decimal? maxQty,
        decimal minAmount, decimal maxAmount, decimal value)
    {
        if (value <= 0 || minQty < 0 || maxQty < 0 || minAmount < 0 || maxAmount < 0
            || maxQty is { } max && max < (minQty ?? 0)
            || maxAmount > 0 && maxAmount < minAmount
            || (minQty ?? 0) == 0 && maxQty is null && minAmount + maxAmount == 0
            || minQty is { } min && !FitsColumn(min)
            || maxQty is { } upper && !FitsColumn(upper))
        {
            return Result.Failure<DiscountTier>(DiscountErrors.InvalidTier);
        }

        return new DiscountTier(Guid.NewGuid(), discountId, minQty, maxQty, minAmount, maxAmount, value);
    }

    public static DiscountTier Rehydrate(Guid id, Guid discountId, decimal? minQuantity, decimal? maxQuantity,
        decimal minAmount, decimal maxAmount, decimal value) =>
        new(id, discountId, minQuantity, maxQuantity, minAmount, maxAmount, value);

    public bool Qualifies(int quantity, decimal amount) =>
        (!MinQuantity.HasValue || quantity >= MinQuantity)
        && (!MaxQuantity.HasValue || quantity <= MaxQuantity)
        && (MinAmount == 0 || amount >= MinAmount)
        && (MaxAmount == 0 || amount <= MaxAmount);

    public bool QualifiesCarton(int quantity, int piecesPerCarton, decimal amount) =>
        piecesPerCarton > 0
        && (!MinQuantity.HasValue || quantity >= ConvertToPieces(MinQuantity.Value, piecesPerCarton))
        && (!MaxQuantity.HasValue || quantity <= ConvertToPieces(MaxQuantity.Value, piecesPerCarton))
        && (MinAmount == 0 || amount >= MinAmount)
        && (MaxAmount == 0 || amount <= MaxAmount);

    /// <summary>
    /// Tier gate for the exact aggregate carton share of every eligible product
    /// (sum of quantity÷piecesPerCarton). Display rounding must not decide this.
    /// </summary>
    public bool QualifiesCartonShare(BigInteger shareNumerator, BigInteger shareDenominator, decimal amount) =>
        shareDenominator > 0
        && (!MinQuantity.HasValue
            || PositiveFractionMath.Compare(shareNumerator, shareDenominator, MinQuantity.Value) >= 0)
        && (!MaxQuantity.HasValue
            || PositiveFractionMath.Compare(shareNumerator, shareDenominator, MaxQuantity.Value) <= 0)
        && (MinAmount == 0 || amount >= MinAmount)
        && (MaxAmount == 0 || amount <= MaxAmount);

    public int? FirstPiecesForMinimum(int piecesPerCarton)
    {
        if (piecesPerCarton <= 0 || !MinQuantity.HasValue)
        {
            return null;
        }

        decimal pieces = ConvertToPieces(MinQuantity.Value, piecesPerCarton);
        return pieces > int.MaxValue ? null : (int)pieces;
    }

    public bool HasSameBounds(DiscountTier other) =>
        MinQuantity == other.MinQuantity && MaxQuantity == other.MaxQuantity
        && MinAmount == other.MinAmount && MaxAmount == other.MaxAmount && Value == other.Value;

    public void Apply(decimal? minQty, decimal? maxQty, decimal minAmount, decimal maxAmount, decimal value)
    {
        MinQuantity = minQty;
        MaxQuantity = maxQty;
        MinAmount = minAmount;
        MaxAmount = maxAmount;
        Value = value;
    }

    private static decimal ConvertToPieces(decimal cartons, int piecesPerCarton) =>
        decimal.Round(cartons * piecesPerCarton, 0, MidpointRounding.AwayFromZero);

    private static bool FitsColumn(decimal value) =>
        value < 1_000_000_000_000m && decimal.Round(value, 6) == value;
}
