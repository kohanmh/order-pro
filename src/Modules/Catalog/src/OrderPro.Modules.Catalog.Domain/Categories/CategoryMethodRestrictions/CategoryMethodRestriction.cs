using OrderPro.Modules.Catalog.Domain.Categories;
namespace OrderPro.Modules.Catalog.Domain.Categories.CategoryMethodRestrictions;

public sealed class CategoryMethodRestriction
{
    private CategoryMethodRestriction()
    {
    }

    private CategoryMethodRestriction(Guid id, Guid categoryId, CatalogMethodKind kind, Guid methodId)
    {
        Id = id;
        CategoryId = categoryId;
        Kind = kind;
        MethodId = methodId;
    }

    public Guid Id { get; private set; }
    public Guid CategoryId { get; private set; }
    public CatalogMethodKind Kind { get; private set; }
    public Guid MethodId { get; private set; }

    public Category Category { get; private set; } = null!;

    public static CategoryMethodRestriction Create(Guid categoryId, CatalogMethodKind kind, Guid methodId)
    {
        return new CategoryMethodRestriction(Guid.NewGuid(), categoryId, kind, methodId);
    }
}
