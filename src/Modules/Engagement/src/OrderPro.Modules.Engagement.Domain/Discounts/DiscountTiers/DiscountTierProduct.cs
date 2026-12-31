using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.Domain.Discounts.DiscountTiers;

public sealed class DiscountTierProduct : Entity<Guid>
{
    private DiscountTierProduct()
    {
    }

    private DiscountTierProduct(Guid id, Guid discountTierId, Guid productId) : base(id)
    {
        DiscountTierId = discountTierId;
        ProductId = productId;
    }

    public Guid DiscountTierId { get; private set; }
    public Guid ProductId { get; private set; }
    public DiscountTier Tier { get; private set; } = null!;

    public static Result<DiscountTierProduct> Create(Guid discountTierId, Guid productId)
    {
        if (discountTierId == Guid.Empty || productId == Guid.Empty)
        {
            return Result.Failure<DiscountTierProduct>(DiscountErrors.InvalidTargeting);
        }

        return new DiscountTierProduct(Guid.NewGuid(), discountTierId, productId);
    }

    public static DiscountTierProduct Rehydrate(Guid id, Guid discountTierId, Guid productId) =>
        new(id, discountTierId, productId);
}
