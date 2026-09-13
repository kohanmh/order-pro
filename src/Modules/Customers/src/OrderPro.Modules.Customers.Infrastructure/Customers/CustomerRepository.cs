using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Infrastructure.Database;

namespace OrderPro.Modules.Customers.Infrastructure.Customers;

internal sealed class CustomerRepository(CustomersDbContext context) : ICustomerRepository
{
    public void Delete(Customer customer) => context.Customers.Remove(customer);

    public async Task<Customer?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        await context.Customers.FindAsync([id], cancellationToken);

    public void Insert(Customer customer) =>
        context.Customers.Add(customer);
}
