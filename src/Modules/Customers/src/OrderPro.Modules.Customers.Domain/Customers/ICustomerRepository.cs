namespace OrderPro.Modules.Customers.Domain.Customers;

public interface ICustomerRepository
{
    Task<Customer?> GetAsync(Guid id, CancellationToken cancellationToken = default);
    void Insert(Customer customer);
    void Delete(Customer customer);
}