using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.Domain.Discounts.DiscountTiers;

public sealed class DiscountTierGiftOption : Entity
{
    private readonly List<DiscountTierGiftOptionItem> _items = [];

    private DiscountTierGiftOption()
    {
    }

    private DiscountTierGiftOption(Guid id, Guid tierId, int sortOrder) : base(id)
    {
        TierId = tierId;
        SortOrder = sortOrder;
    }

    public Guid TierId { get; private set; }
    public int SortOrder { get; private set; }
    public DiscountTier Tier { get; private set; } = null!;
    public IReadOnlyCollection<DiscountTierGiftOptionItem> Items => _items.AsReadOnly();

    public static Result<DiscountTierGiftOption> Create(
        Guid tierId,
        int sortOrder,
        IReadOnlyList<(Guid ProductId, int Quantity, string? Unit)> items)
    {
        if (tierId == Guid.Empty || sortOrder < 0 || items.Count == 0)
        {
            return Result.Failure<DiscountTierGiftOption>(DiscountErrors.InvalidTier);
        }

        var option = new DiscountTierGiftOption(Guid.NewGuid(), tierId, sortOrder);
        foreach ((Guid productId, int quantity, string? unit) in items)
        {
            Result<DiscountTierGiftOptionItem> item = DiscountTierGiftOptionItem.Create(
                option.Id,
                productId,
                quantity,
                unit);
            if (item.IsFailure)
            {
                return Result.Failure<DiscountTierGiftOption>(item.Error);
            }

            option._items.Add(item.Value);
        }

        return option;
    }

    public static DiscountTierGiftOption Rehydrate(
        Guid id,
        Guid tierId,
        int sortOrder,
        IReadOnlyList<DiscountTierGiftOptionItem> items)
    {
        var option = new DiscountTierGiftOption(id, tierId, sortOrder);
        option._items.AddRange(items);
        return option;
    }
}
