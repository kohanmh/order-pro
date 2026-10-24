using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Engagement.Domain.Discounts;

public sealed class DiscountCustomer : Entity
{
    private DiscountCustomer()
    {
    }

    public Guid Id { get; private set; }
    public Guid DiscountId { get; private set; }
    public Guid CustomerId { get; private set; }

    public Discount Discount { get; private set; } = null!;

    public static Result<DiscountCustomer> Create(Guid discountId, Guid customerId)
    {
        if (discountId == Guid.Empty || customerId == Guid.Empty)
        {
            return Result.Failure<DiscountCustomer>(DiscountErrors.InvalidTargeting);
        }

        return new DiscountCustomer
        {
            Id = Guid.NewGuid(),
            DiscountId = discountId,
            CustomerId = customerId
        };
    }

    public static DiscountCustomer Rehydrate(Guid id, Guid discountId, Guid customerId) =>
        new()
        {
            Id = id,
            DiscountId = discountId,
            CustomerId = customerId
        };
}
