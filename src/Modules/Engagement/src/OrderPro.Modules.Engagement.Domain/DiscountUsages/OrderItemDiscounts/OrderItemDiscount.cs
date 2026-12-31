
using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Domain.DiscountUsages;
namespace OrderPro.Modules.Engagement.Domain.DiscountUsages.OrderItemDiscounts;

public sealed class OrderItemDiscount : Entity<Guid>
{
    private OrderItemDiscount()
    {
    }

    private OrderItemDiscount(
        Guid id,
        Guid itemId,
        Guid orderId,
        Guid? promotionId,
        Guid? discountId,
        Guid usageId,
        decimal amount,
        DateTime now)
        : base(id)
    {
        OrderItemId = itemId;
        OrderId = orderId;
        PromotionId = promotionId;
        DiscountId = discountId;
        DiscountUsageId = usageId;
        Amount = amount;
        CreatedAtUtc = now;
    }

    public Guid OrderItemId { get; private set; }
    public Guid OrderId { get; private set; }
    public Guid? PromotionId { get; private set; }
    public Guid? DiscountId { get; private set; }
    public Guid DiscountUsageId { get; private set; }
    public decimal Amount { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }

    public DiscountUsage DiscountUsage { get; private set; } = null!;
    public Discount? Discount { get; private set; }

    public static Result<OrderItemDiscount> Allocate(
        Guid itemId,
        Guid orderId,
        Guid promotionId,
        Guid usageId,
        decimal amount,
        DateTime now) =>
        Create(itemId, orderId, promotionId, null, usageId, amount, now);

    public static Result<OrderItemDiscount> AllocateDiscount(
        Guid itemId,
        Guid orderId,
        Guid discountId,
        Guid usageId,
        long amountMinorUnits,
        DateTime now) =>
        Create(itemId, orderId, null, discountId, usageId, amountMinorUnits, now);

    private static Result<OrderItemDiscount> Create(
        Guid itemId,
        Guid orderId,
        Guid? promotionId,
        Guid? discountId,
        Guid usageId,
        decimal amount,
        DateTime now)
    {
        if ((promotionId.HasValue ? 1 : 0) + (discountId.HasValue ? 1 : 0) != 1)
        {
            return Result.Failure<OrderItemDiscount>(DiscountErrors.InvalidUsageSource);
        }

        if (amount < 0)
        {
            return Result.Failure<OrderItemDiscount>(DiscountErrors.InvalidUsageAmount);
        }

        return new OrderItemDiscount(
            Guid.NewGuid(),
            itemId,
            orderId,
            promotionId,
            discountId,
            usageId,
            amount,
            now);
    }
}
