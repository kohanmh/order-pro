



using OrderPro.Modules.Customers.Domain.StoreCategories;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Domain.Stores.StoreCategoryMemberships;

public sealed class StoreCategoryMembership : Entity<Guid>
{
    private StoreCategoryMembership()
    {
    }

    private StoreCategoryMembership(Guid id, Guid storeId, Guid categoryId)
        : base(id)
    {
        StoreId = storeId;
        CategoryId = categoryId;
    }

    public Guid StoreId { get; private set; }
    public Guid CategoryId { get; private set; }

    public Store Store { get; private set; } = null!;
    public StoreCategory Category { get; private set; } = null!;

    public static StoreCategoryMembership Create(Guid storeId, Guid categoryId)
    {
        return new StoreCategoryMembership(Guid.NewGuid(), storeId, categoryId);
    }
}
