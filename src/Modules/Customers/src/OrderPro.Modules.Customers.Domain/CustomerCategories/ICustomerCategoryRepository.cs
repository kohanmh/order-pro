namespace OrderPro.Modules.Customers.Domain.CustomerCategories;

public interface ICustomerCategoryRepository
{
    Task<CustomerCategory?> GetAsync(int id, CancellationToken cancellationToken = default);
    void Insert(CustomerCategory customerCategory);
    void Delete(CustomerCategory customerCategory);
}