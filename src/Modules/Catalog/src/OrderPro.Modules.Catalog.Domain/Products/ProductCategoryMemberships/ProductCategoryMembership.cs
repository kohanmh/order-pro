
using OrderPro.Modules.Catalog.Domain.Categories;
using OrderPro.Modules.Catalog.Domain.Products;
namespace OrderPro.Modules.Catalog.Domain.Products.ProductCategoryMemberships;

public sealed class ProductCategoryMembership
{
    private ProductCategoryMembership()
    {
    }

    private ProductCategoryMembership(Guid id, Guid productId, Guid categoryId)
    {
        Id = id;
        ProductId = productId;
        CategoryId = categoryId;
    }

    public Guid Id { get; private set; }
    public Guid ProductId { get; private set; }
    public Guid CategoryId { get; private set; }

    public Product Product { get; private set; } = null!;
    public Category Category { get; private set; } = null!;

    public static ProductCategoryMembership Create(Guid productId, Guid categoryId) =>
        Create(Guid.NewGuid(), productId, categoryId).Value;

    public static Result<ProductCategoryMembership> Create(Guid id, Guid productId, Guid categoryId)
    {
        if (id == Guid.Empty)
        {
            return Result.Failure<ProductCategoryMembership>(ProductErrors.CategoryMembershipIdRequired);
        }

        if (productId == Guid.Empty)
        {
            return Result.Failure<ProductCategoryMembership>(ProductErrors.CategoryMembershipProductRequired);
        }

        if (categoryId == Guid.Empty)
        {
            return Result.Failure<ProductCategoryMembership>(ProductErrors.CategoryMembershipCategoryRequired);
        }

        return new ProductCategoryMembership(id, productId, categoryId);
    }
}
