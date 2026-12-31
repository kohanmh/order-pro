
using OrderPro.Modules.Engagement.Domain.Discounts;
namespace OrderPro.Modules.Engagement.Domain.Discounts.DiscountProducts;

public sealed class DiscountProduct : Entity<Guid>
{
    private DiscountProduct()
    {
    }
    private DiscountProduct(Guid id, Guid discountId, Guid productId, int quantity) : base(id)
    {
        DiscountId = discountId;
        ProductId = productId;
        Quantity = quantity;
    }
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

        return new DiscountProduct(Guid.NewGuid(), discountId, productId, quantity);
    }

    public static DiscountProduct Rehydrate(Guid id, Guid discountId, Guid productId, int quantity = 0) =>
        new(id, discountId, productId, quantity);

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
