using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Engagement.Domain.Discounts;

public sealed class DiscountStoreCategory : Entity
{
    private DiscountStoreCategory()
    {
    }

    public Guid Id { get; private set; }
    public Guid DiscountId { get; private set; }
    public Guid StoreCategoryId { get; private set; }

    public Discount Discount { get; private set; } = null!;

    public static Result<DiscountStoreCategory> Create(Guid discountId, Guid storeCategoryId)
    {
        if (discountId == Guid.Empty || storeCategoryId == Guid.Empty)
        {
            return Result.Failure<DiscountStoreCategory>(DiscountErrors.InvalidTargeting);
        }

        return new DiscountStoreCategory
        {
            Id = Guid.NewGuid(),
            DiscountId = discountId,
            StoreCategoryId = storeCategoryId
        };
    }

    public static DiscountStoreCategory Rehydrate(Guid id, Guid discountId, Guid storeCategoryId) =>
        new()
        {
            Id = id,
            DiscountId = discountId,
            StoreCategoryId = storeCategoryId
        };
}
