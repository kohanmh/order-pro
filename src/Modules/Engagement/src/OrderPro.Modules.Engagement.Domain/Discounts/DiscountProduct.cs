using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Engagement.Domain.Discounts;

public sealed class DiscountProduct : Entity
{
    private DiscountProduct()
    {
    }

    public Guid Id { get; private set; }
    public Guid DiscountId { get; private set; }
    public Guid ProductId { get; private set; }

    public Discount Discount { get; private set; } = null!;

    public static Result<DiscountProduct> Create(Guid discountId, Guid productId)
    {
        if (discountId == Guid.Empty || productId == Guid.Empty)
        {
            return Result.Failure<DiscountProduct>(DiscountErrors.InvalidTargeting);
        }

        return new DiscountProduct
        {
            Id = Guid.NewGuid(),
            DiscountId = discountId,
            ProductId = productId
        };
    }

    public static DiscountProduct Rehydrate(Guid id, Guid discountId, Guid productId) =>
        new()
        {
            Id = id,
            DiscountId = discountId,
            ProductId = productId
        };
}
