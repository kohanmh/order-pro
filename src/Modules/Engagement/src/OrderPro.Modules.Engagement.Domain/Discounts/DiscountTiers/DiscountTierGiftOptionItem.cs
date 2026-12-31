using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.Domain.Discounts.DiscountTiers;

public sealed class DiscountTierGiftOptionItem : Entity<Guid>
{
    private DiscountTierGiftOptionItem()
    {
    }

    private DiscountTierGiftOptionItem(Guid id, Guid optionId, Guid productId, int quantity, string unit)
        : base(id)
    {
        OptionId = optionId;
        ProductId = productId;
        Quantity = quantity;
        Unit = unit;
    }

    public Guid OptionId { get; private set; }
    public Guid ProductId { get; private set; }
    public int Quantity { get; private set; }
    public string Unit { get; private set; } = null!;
    public DiscountTierGiftOption Option { get; private set; } = null!;

    public static Result<DiscountTierGiftOptionItem> Create(Guid optionId, Guid productId, int quantity, string? unit)
    {
        string normalized = (unit ?? string.Empty).Trim();
        if (optionId == Guid.Empty
            || productId == Guid.Empty
            || quantity <= 0
            || normalized.Length is 0 or > 20)
        {
            return Result.Failure<DiscountTierGiftOptionItem>(DiscountErrors.InvalidTier);
        }

        return new DiscountTierGiftOptionItem(Guid.NewGuid(), optionId, productId, quantity, normalized);
    }

    public static DiscountTierGiftOptionItem Rehydrate(
        Guid id,
        Guid optionId,
        Guid productId,
        int quantity,
        string unit) =>
        new(id, optionId, productId, quantity, unit);
}
