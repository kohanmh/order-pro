using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Domain.Categories;
namespace OrderPro.Modules.Catalog.Domain.Categories.CategoryMethodRestrictions;

public sealed class CategoryMethodRestriction : Entity<Guid>
{
    private CategoryMethodRestriction()
    {
    }

    private CategoryMethodRestriction(Guid id, Guid categoryId, CatalogMethodKind kind, Guid methodId)
        : base(id)
    {
        CategoryId = categoryId;
        Kind = kind;
        MethodId = methodId;
    }

    public Guid CategoryId { get; private set; }
    public CatalogMethodKind Kind { get; private set; }
    public Guid MethodId { get; private set; }

    public Category Category { get; private set; } = null!;

    public static CategoryMethodRestriction Create(Guid categoryId, CatalogMethodKind kind, Guid methodId)
    {
        return new CategoryMethodRestriction(Guid.NewGuid(), categoryId, kind, methodId);
    }
}
