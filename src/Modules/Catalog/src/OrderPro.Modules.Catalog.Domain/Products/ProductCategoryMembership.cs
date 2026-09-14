using OrderPro.Modules.Catalog.Domain.Categories;

namespace OrderPro.Modules.Catalog.Domain.Products;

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

    public static ProductCategoryMembership Create(Guid productId, Guid categoryId)
    {
        return new ProductCategoryMembership(Guid.NewGuid(), productId, categoryId);
    }
}
