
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
        decimal value)
        : base(id)
    {
        DiscountId = discountId;
        MinQuantity = minQuantity;
        MaxQuantity = maxQuantity;
        MinAmount = minAmount;
        MaxAmount = maxAmount;
        Value = value;
    }

    public Guid DiscountId { get; private set; }
    public int MinQuantity { get; private set; }
    public int MaxQuantity { get; private set; }
    public decimal MinAmount { get; private set; }
    public decimal MaxAmount { get; private set; }
    public decimal Value { get; private set; }

    public Discount Discount { get; private set; } = null!;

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

    public static DiscountTier Rehydrate(
        Guid id,
        Guid discountId,
        int minQuantity,
        int maxQuantity,
        decimal minAmount,
        decimal maxAmount,
        decimal value)
    {
        return new DiscountTier(
            id,
            discountId,
            minQuantity,
            maxQuantity,
            minAmount,
            maxAmount,
            value);
    }

    public bool Qualifies(int quantity, decimal amount) =>
        (MinQuantity == 0 || quantity >= MinQuantity)
        && (MaxQuantity == 0 || quantity <= MaxQuantity)
        && (MinAmount == 0 || amount >= MinAmount)
        && (MaxAmount == 0 || amount <= MaxAmount);

    public bool HasSameBounds(DiscountTier other) =>
        MinQuantity == other.MinQuantity
        && MaxQuantity == other.MaxQuantity
        && MinAmount == other.MinAmount
        && MaxAmount == other.MaxAmount
        && Value == other.Value;

    public void Apply(
        int minQty,
        int maxQty,
        decimal minAmount,
        decimal maxAmount,
        decimal value)
    {
        MinQuantity = minQty;
        MaxQuantity = maxQty;
        MinAmount = minAmount;
        MaxAmount = maxAmount;
        Value = value;
    }
}
