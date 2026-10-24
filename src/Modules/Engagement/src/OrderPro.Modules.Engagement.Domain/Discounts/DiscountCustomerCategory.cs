using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Engagement.Domain.Discounts;

public sealed class DiscountCustomerCategory : Entity
{
    private DiscountCustomerCategory()
    {
    }

    public Guid Id { get; private set; }
    public Guid DiscountId { get; private set; }
    public Guid CustomerCategoryId { get; private set; }

    public Discount Discount { get; private set; } = null!;

    public static Result<DiscountCustomerCategory> Create(Guid discountId, Guid customerCategoryId)
    {
        if (discountId == Guid.Empty || customerCategoryId == Guid.Empty)
        {
            return Result.Failure<DiscountCustomerCategory>(DiscountErrors.InvalidTargeting);
        }

        return new DiscountCustomerCategory
        {
            Id = Guid.NewGuid(),
            DiscountId = discountId,
            CustomerCategoryId = customerCategoryId
        };
    }

    public static DiscountCustomerCategory Rehydrate(Guid id, Guid discountId, Guid customerCategoryId) =>
        new()
        {
            Id = id,
            DiscountId = discountId,
            CustomerCategoryId = customerCategoryId
        };
}
