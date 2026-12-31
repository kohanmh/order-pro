
using OrderPro.Modules.Engagement.Domain.Discounts;
namespace OrderPro.Modules.Engagement.Domain.Discounts.DiscountCustomerCategories;

public sealed class DiscountCustomerCategory : Entity<Guid>
{
    private DiscountCustomerCategory()
    {
    }
    private DiscountCustomerCategory(Guid id, Guid discountId, Guid customerCategoryId) : base(id)
    {
        DiscountId = discountId;
        CustomerCategoryId = customerCategoryId;
    }
    public Guid DiscountId { get; private set; }
    public Guid CustomerCategoryId { get; private set; }

    public Discount Discount { get; private set; } = null!;

    public static Result<DiscountCustomerCategory> Create(Guid discountId, Guid customerCategoryId)
    {
        if (discountId == Guid.Empty || customerCategoryId == Guid.Empty)
        {
            return Result.Failure<DiscountCustomerCategory>(DiscountErrors.InvalidTargeting);
        }

        return new DiscountCustomerCategory(Guid.NewGuid(), discountId, customerCategoryId);
    }

    public static DiscountCustomerCategory Rehydrate(Guid id, Guid discountId, Guid customerCategoryId) =>
        new(id, discountId, customerCategoryId);
}
