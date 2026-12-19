
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Domain.Customers.CustomerMemberships;

public sealed class CustomerMembership : Entity<Guid>
{
    private CustomerMembership()
    {
    }

    private CustomerMembership(Guid id, Guid userId, Guid customerId)
        : base(id)
    {
        UserId = userId;
        CustomerId = customerId;
    }

    public Guid UserId { get; private set; }
    public Guid CustomerId { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public Customer Customer { get; private set; } = null!;

    public static CustomerMembership Create(Guid userId, Guid customerId)
    {
        return new CustomerMembership(Guid.NewGuid(), userId, customerId);
    }
}
