namespace OrderPro.Modules.Customers.Domain.Customers;

public sealed class StoreCategoryMembership
{
    private StoreCategoryMembership() { }
    private StoreCategoryMembership(Guid id, Guid storeId, Guid categoryId)
    {
        Id = id;
        StoreId = storeId;
        CategoryId = categoryId;
    }
    public Guid Id { get; private set; }
    public Guid StoreId { get; private set; }
    public Guid CategoryId { get; private set; }

    public static StoreCategoryMembership Create(Guid storeId, Guid categoryId)
    {
        return new StoreCategoryMembership(Guid.NewGuid(), storeId, categoryId);
    }
}