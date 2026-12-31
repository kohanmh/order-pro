
using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Domain.Promotions;
namespace OrderPro.Modules.Engagement.Domain.DiscountUsages;

public sealed class DiscountUsage : Entity<Guid>
{
    private DiscountUsage()
    {
    }
    private DiscountUsage(
        Guid id,
        Guid? promotionId,
        Guid? discountId,
        Guid orderId,
        Guid customerId,
        decimal amount,
        string description,
        Guid? actorId,
        DateTime now) : base(id)
    {
        PromotionId = promotionId;
        DiscountId = discountId;
        OrderId = orderId;
        CustomerId = customerId;
        Amount = amount;
        Description = description;
        CreatedBy = actorId;
        CreatedAtUtc = now;
    }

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

        return new DiscountUsage(
            Guid.NewGuid(),
            promotionId,
            discountId,
            orderId,
            customerId,
            amount,
            (description ?? string.Empty).Trim(),
            actorId,
            now);
    }
}
