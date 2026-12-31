
using OrderPro.Modules.Engagement.Domain.Discounts;
namespace OrderPro.Modules.Engagement.Domain.Discounts.DiscountCustomers;

public sealed class DiscountCustomer : Entity<Guid>
{
    private DiscountCustomer()
    {
    }
    private DiscountCustomer(Guid id, Guid discountId, Guid customerId) : base(id)
    {
        DiscountId = discountId;
        CustomerId = customerId;
    }

    public Guid DiscountId { get; private set; }
    public Guid CustomerId { get; private set; }

    public Discount Discount { get; private set; } = null!;

    public static Result<DiscountCustomer> Create(Guid discountId, Guid customerId)
    {
        if (discountId == Guid.Empty || customerId == Guid.Empty)
        {
            return Result.Failure<DiscountCustomer>(DiscountErrors.InvalidTargeting);
        }

        return new DiscountCustomer(Guid.NewGuid(), discountId, customerId);
    }

    public static DiscountCustomer Rehydrate(Guid id, Guid discountId, Guid customerId) =>
        new DiscountCustomer(id, discountId, customerId);
}
