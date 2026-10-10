using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Domain.Promotions;

namespace OrderPro.Modules.Engagement.Domain.Discounts;

public sealed class DiscountUsage : Entity
{
    private DiscountUsage()
    {
    }

    public Guid Id { get; private set; }
    public Guid? PromotionId { get; private set; }
    public Guid? DiscountId { get; private set; }
    public Guid OrderId { get; private set; }
    public Guid CustomerId { get; private set; }
    public decimal Amount { get; private set; }
    public string Description { get; private set; } = null!;
    public Guid? CreatedBy { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }

    public Promotion? Promotion { get; private set; }
    public Discount? Discount { get; private set; }

    public static Result<DiscountUsage> Record(
        Guid promotionId,
        Guid orderId,
        Guid customerId,
        decimal amount,
        string description,
        Guid? actorId,
        DateTime now) =>
        Create(promotionId, null, orderId, customerId, amount, description, actorId, now);

    public static Result<DiscountUsage> RecordDiscount(
        Guid discountId,
        Guid orderId,
        Guid customerId,
        long amountMinorUnits,
        string description,
        Guid? actorId,
        DateTime now) =>
        Create(null, discountId, orderId, customerId, amountMinorUnits, description, actorId, now);

    private static Result<DiscountUsage> Create(
        Guid? promotionId,
        Guid? discountId,
        Guid orderId,
        Guid customerId,
        decimal amount,
        string description,
        Guid? actorId,
        DateTime now)
    {
        if ((promotionId.HasValue ? 1 : 0) + (discountId.HasValue ? 1 : 0) != 1)
        {
            return Result.Failure<DiscountUsage>(DiscountErrors.InvalidUsageSource);
        }

        if (amount <= 0)
        {
            return Result.Failure<DiscountUsage>(DiscountErrors.InvalidUsageAmount);
        }

        return new DiscountUsage
        {
            Id = Guid.NewGuid(),
            PromotionId = promotionId,
            DiscountId = discountId,
            OrderId = orderId,
            CustomerId = customerId,
            Amount = amount,
            Description = (description ?? string.Empty).Trim(),
            CreatedBy = actorId,
            CreatedAtUtc = now
        };
    }
}

public sealed class OrderItemDiscount : Entity
{
    private OrderItemDiscount()
    {
    }

    public Guid Id { get; private set; }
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

        return new OrderItemDiscount
        {
            Id = Guid.NewGuid(),
            OrderItemId = itemId,
            OrderId = orderId,
            PromotionId = promotionId,
            DiscountId = discountId,
            DiscountUsageId = usageId,
            Amount = amount,
            CreatedAtUtc = now
        };
    }
}
