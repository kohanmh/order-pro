namespace OrderPro.Modules.Customers.Domain.Customers;

public sealed class CustomerCategoryMembership
{
    private CustomerCategoryMembership() { }
    private CustomerCategoryMembership(Guid id, Guid customerId, Guid categoryId)
    {
        Id = id;
        CustomerId = customerId;
        CategoryId = categoryId;
    }
    public Guid Id { get; private set; }
    public Guid CustomerId { get; private set; }
    public Guid CategoryId { get; private set; }

    public static CustomerCategoryMembership Create(Guid customerId, Guid categoryId)
    {
        return new CustomerCategoryMembership(Guid.NewGuid(), customerId, categoryId);
    }
}