namespace OrderPro.Modules.Customers.Domain.Customers;

public sealed class CustomerMembership
{
    private CustomerMembership() { }
    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public Guid CustomerId { get; private set; }
    public byte[] RowVersion { get; private set; }
    public CustomerMembership Create(Guid userId, Guid customerId)
    {
        return new CustomerMembership() { UserId = userId, CustomerId = customerId };
    }
}