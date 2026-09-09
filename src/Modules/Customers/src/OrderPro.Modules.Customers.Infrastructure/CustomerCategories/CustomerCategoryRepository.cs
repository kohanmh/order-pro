using OrderPro.Modules.Customers.Domain.CustomerCategories;
using OrderPro.Modules.Customers.Infrastructure.Database;

namespace OrderPro.Modules.Customers.Infrastructure.CustomerCategories;

internal sealed class CustomerCategoryRepository(CustomersDbContext context) : ICustomerCategoryRepository
{
    public async Task<CustomerCategory?> GetAsync(int id, CancellationToken cancellationToken = default) =>
        await context.CustomerCategories.FindAsync([id], cancellationToken);
    public void Insert(CustomerCategory customerCategory) =>
        context.CustomerCategories.Add(customerCategory);
    public void Delete(CustomerCategory customerCategory) =>
        context.CustomerCategories.Remove(customerCategory);
}