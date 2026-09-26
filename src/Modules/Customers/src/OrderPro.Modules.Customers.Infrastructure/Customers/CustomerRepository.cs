using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Infrastructure.Database;

namespace OrderPro.Modules.Customers.Infrastructure.Customers;

internal sealed class CustomerRepository(CustomersDbContext context) : ICustomerRepository
{
    public void Delete(Customer customer) => context.Customers.Remove(customer);

    public async Task<Customer?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        await context.Customers.FindAsync([id], cancellationToken);

    public async Task<Customer?> GetWithCreditAsync(Guid id, CancellationToken cancellationToken = default) =>
        await context.Customers
            .Include(x => x.CreditLedgers)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task<Customer?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken = default) =>
        await context.Customers
            .Include(x => x.CategoryMemberships)
            .Include(x => x.Memberships)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public void Insert(Customer customer) => context.Customers.Add(customer);

    public async Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default) =>
        await context.Customers.AnyAsync(x => x.Id == id, cancellationToken);

    public async Task<bool> ExistAllAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0)
        {
            return true;
        }

        int count = await context.Customers.CountAsync(x => ids.Contains(x.Id), cancellationToken);
        return count == ids.Count;
    }

    public async Task<bool> IsCodeTakenAsync(string code, Guid? excludeId, CancellationToken cancellationToken = default) =>
        await context.Customers.AnyAsync(x => x.Code == code && (excludeId == null || x.Id != excludeId), cancellationToken);

    public void SetOriginalRowVersion(Customer customer, byte[] rowVersion) =>
        context.Entry(customer).Property(x => x.RowVersion).OriginalValue = rowVersion;

    public async Task<CustomerCreditLedger?> GetLedgerByIdempotencyKeyAsync(string key, CancellationToken cancellationToken = default) =>
        await context.CustomerCreditLedgers.AsNoTracking()
            .FirstOrDefaultAsync(x => x.IdempotencyKey == key, cancellationToken);

    public Task<bool> HasCategoryMembershipAsync(
        Guid customerId,
        Guid categoryId,
        CancellationToken cancellationToken = default) =>
        context.CustomerCategoryMemberships.AnyAsync(
            x => x.CustomerId == customerId && x.CategoryId == categoryId,
            cancellationToken);

    public void AddCategoryMembership(CustomerCategoryMembership membership) =>
        context.CustomerCategoryMemberships.Add(membership);

    public void RemoveCategoryMembership(CustomerCategoryMembership membership) =>
        context.CustomerCategoryMemberships.Remove(membership);

    public Task<CustomerCategoryMembership?> GetCategoryMembershipAsync(Guid customerId, Guid categoryId, CancellationToken cancellationToken = default) =>
        context.CustomerCategoryMemberships.FirstOrDefaultAsync(x => x.CustomerId == customerId && x.CategoryId == categoryId, cancellationToken);
}
