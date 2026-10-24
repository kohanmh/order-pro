using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Engagement.Domain.Discounts;

public sealed class DiscountCatalogCategory : Entity
{
    private DiscountCatalogCategory()
    {
    }

    public Guid Id { get; private set; }
    public Guid DiscountId { get; private set; }
    public Guid CategoryId { get; private set; }

    public Discount Discount { get; private set; } = null!;

    public static Result<DiscountCatalogCategory> Create(Guid discountId, Guid categoryId)
    {
        if (discountId == Guid.Empty || categoryId == Guid.Empty)
        {
            return Result.Failure<DiscountCatalogCategory>(DiscountErrors.InvalidTargeting);
        }

        return new DiscountCatalogCategory
        {
            Id = Guid.NewGuid(),
            DiscountId = discountId,
            CategoryId = categoryId
        };
    }

    public static DiscountCatalogCategory Rehydrate(Guid id, Guid discountId, Guid categoryId) =>
        new()
        {
            Id = id,
            DiscountId = discountId,
            CategoryId = categoryId
        };
}
