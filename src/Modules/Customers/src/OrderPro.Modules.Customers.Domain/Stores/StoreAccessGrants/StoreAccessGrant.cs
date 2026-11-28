



using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Stores;
namespace OrderPro.Modules.Customers.Domain.Stores.StoreAccessGrants;

public sealed class StoreAccessGrant
{
    private StoreAccessGrant()
    {
    }

    private StoreAccessGrant(Guid id, Guid userId, Guid customerId, Guid storeId)
    {
        Id = id;
        UserId = userId;
        CustomerId = customerId;
        StoreId = storeId;
    }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public Guid CustomerId { get; private set; }
    public Guid StoreId { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public Customer Customer { get; private set; } = null!;
    public Store Store { get; private set; } = null!;

    public static StoreAccessGrant Create(Guid userId, Guid customerId, Guid storeId)
    {
        return new StoreAccessGrant(Guid.NewGuid(), userId, customerId, storeId);
    }
}
