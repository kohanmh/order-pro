using OrderPro.Modules.Customers.Domain.CustomerCategories;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Customers.Infrastructure.Database;

namespace OrderPro.Modules.Customers.Infrastructure.CustomerCategories;

internal sealed class CustomerCategoryRepository(CustomersDbContext context) : ICustomerCategoryRepository
{
    public async Task<CustomerCategory?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        await context.CustomerCategories.FindAsync([id], cancellationToken);
    public void Insert(CustomerCategory customerCategory) =>
        context.CustomerCategories.Add(customerCategory);
    public void Delete(CustomerCategory customerCategory) =>
        context.CustomerCategories.Remove(customerCategory);

    public async Task<bool> IsSlugUniqueAsync(Guid id, string slug, CancellationToken cancellationToken)
    {
        return !await context.CustomerCategories
            .AnyAsync(c => (id == Guid.Empty || c.Id != id) && c.Slug == slug, cancellationToken);
    }

    public async Task<bool> AreAllActiveAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
    {
        if (ids.Count == 0)
        {
            return true;
        }

        int count = await context.CustomerCategories
            .CountAsync(x => x.IsActive && ids.Contains(x.Id), cancellationToken);

        return count == ids.Count;
    }

    public void SetOriginalRowVersion(CustomerCategory category, byte[] rowVersion) =>
        context.Entry(category).Property(x => x.RowVersion).OriginalValue = rowVersion;
}

