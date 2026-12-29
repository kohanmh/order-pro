using OrderPro.BuildingBlocks.Domain;

using OrderPro.Modules.Catalog.Domain.HomepageSections;
using OrderPro.Modules.Catalog.Domain.Products;
namespace OrderPro.Modules.Catalog.Domain.HomepageSections.HomepageSectionProducts;

public sealed class HomepageSectionProduct : Entity<Guid>
{
    private HomepageSectionProduct()
    {
    }

    private HomepageSectionProduct(Guid id, Guid sectionId, Guid productId, int sortOrder)
        : base(id)
    {
        SectionId = sectionId;
        ProductId = productId;
        SortOrder = sortOrder;
    }

    public Guid SectionId { get; private set; }
    public Guid ProductId { get; private set; }
    public int SortOrder { get; private set; }

    public HomepageSection Section { get; private set; } = null!;
    public Product Product { get; private set; } = null!;

    public static HomepageSectionProduct Create(Guid sectionId, Guid productId, int sortOrder)
    {
        return new HomepageSectionProduct(Guid.NewGuid(), sectionId, productId, sortOrder);
    }

    public void SetSortOrder(int sortOrder) => SortOrder = sortOrder;
}
