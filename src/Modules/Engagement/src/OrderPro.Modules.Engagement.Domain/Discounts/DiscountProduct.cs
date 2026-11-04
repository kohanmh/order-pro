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
    public int Quantity { get; private set; }

    public Discount Discount { get; private set; } = null!;

    public static Result<DiscountProduct> Create(Guid discountId, Guid productId, int quantity = 0)
    {
        if (discountId == Guid.Empty || productId == Guid.Empty || quantity < 0)
        {
            return Result.Failure<DiscountProduct>(DiscountErrors.InvalidTargeting);
        }

        return new DiscountProduct
        {
            Id = Guid.NewGuid(),
            DiscountId = discountId,
            ProductId = productId,
            Quantity = quantity
        };
    }

    public static DiscountProduct Rehydrate(Guid id, Guid discountId, Guid productId, int quantity = 0) =>
        new()
        {
            Id = id,
            DiscountId = discountId,
            ProductId = productId,
            Quantity = quantity
        };

    public Result SetQuantity(int quantity)
    {
        if (quantity < 0)
        {
            return Result.Failure(DiscountErrors.InvalidTargeting);
        }

        Quantity = quantity;
        return Result.Success();
    }
}
