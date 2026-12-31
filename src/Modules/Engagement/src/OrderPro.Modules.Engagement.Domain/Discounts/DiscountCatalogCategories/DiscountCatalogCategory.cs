
using OrderPro.Modules.Engagement.Domain.Discounts;
namespace OrderPro.Modules.Engagement.Domain.Discounts.DiscountCatalogCategories;

public sealed class DiscountCatalogCategory : Entity<Guid>
{
    private DiscountCatalogCategory()
    {
    }
    private DiscountCatalogCategory(Guid id, Guid discountId, Guid categoryId) : base(id)
    {
        DiscountId = discountId;
        CategoryId = categoryId;
    }

    public Guid DiscountId { get; private set; }
    public Guid CategoryId { get; private set; }

    public Discount Discount { get; private set; } = null!;

    public static Result<DiscountCatalogCategory> Create(Guid discountId, Guid categoryId)
    {
        if (discountId == Guid.Empty || categoryId == Guid.Empty)
        {
            return Result.Failure<DiscountCatalogCategory>(DiscountErrors.InvalidTargeting);
        }

        return new DiscountCatalogCategory(Guid.NewGuid(), discountId, categoryId);
    }

    public static DiscountCatalogCategory Rehydrate(Guid id, Guid discountId, Guid categoryId) =>
        new(id, discountId, categoryId);
}
