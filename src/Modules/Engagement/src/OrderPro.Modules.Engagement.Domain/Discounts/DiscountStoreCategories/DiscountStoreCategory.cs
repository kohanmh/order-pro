
using OrderPro.Modules.Engagement.Domain.Discounts;
namespace OrderPro.Modules.Engagement.Domain.Discounts.DiscountStoreCategories;

public sealed class DiscountStoreCategory : Entity<Guid>
{
    private DiscountStoreCategory()
    {
    }

    private DiscountStoreCategory(Guid id, Guid discountId, Guid storeCategoryId)
        : base(id)
    {
        DiscountId = discountId;
        StoreCategoryId = storeCategoryId;
    }

    public Guid DiscountId { get; private set; }
    public Guid StoreCategoryId { get; private set; }

    public Discount Discount { get; private set; } = null!;

    public static Result<DiscountStoreCategory> Create(Guid discountId, Guid storeCategoryId)
    {
        if (discountId == Guid.Empty || storeCategoryId == Guid.Empty)
        {
            return Result.Failure<DiscountStoreCategory>(DiscountErrors.InvalidTargeting);
        }

        return new DiscountStoreCategory(Guid.NewGuid(), discountId, storeCategoryId);
    }

    public static DiscountStoreCategory Rehydrate(Guid id, Guid discountId, Guid storeCategoryId) =>
        new(id, discountId, storeCategoryId);
}
