



using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Domain.Stores.StoreAccessGrants;

public sealed class StoreAccessGrant : Entity<Guid>
{
    private StoreAccessGrant()
    {
    }

    private StoreAccessGrant(Guid id, Guid userId, Guid customerId, Guid storeId)
        : base(id)
    {
        UserId = userId;
        CustomerId = customerId;
        StoreId = storeId;
    }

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
