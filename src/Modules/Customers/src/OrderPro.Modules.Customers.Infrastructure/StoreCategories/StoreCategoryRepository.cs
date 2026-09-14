using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Customers.Domain.StoreCategories;
using OrderPro.Modules.Customers.Infrastructure.Database;

namespace OrderPro.Modules.Customers.Infrastructure.StoreCategories;

internal sealed class StoreCategoryRepository(CustomersDbContext dbContext) : IStoreCategoryRepository
{
    public void Insert(StoreCategory category) =>
        dbContext.StoreCategories.Add(category);

    public async Task<StoreCategory?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        await dbContext.StoreCategories.FirstOrDefaultAsync(c => c.Id == id, cancellationToken);

    public async Task<bool> IsNameUniqueAsync(string name, Guid excludeId, CancellationToken cancellationToken)
    {
        return !await dbContext.StoreCategories
            .AnyAsync(c => (excludeId == Guid.Empty || c.Id != excludeId) && c.Name == name, cancellationToken);
    }

    public async Task<bool> HasDefaultCategoryAsync(Guid excludeId, CancellationToken cancellationToken)
    {
        return await dbContext.StoreCategories
            .AnyAsync(c => c.IsDefault && c.Id != excludeId, cancellationToken);
    }

    public void Delete(StoreCategory storeCategory) =>
        dbContext.StoreCategories.Remove(storeCategory);

    public async Task<bool> ExistAllAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
    {
        if (ids.Count == 0)
        {
            return true;
        }

        int count = await dbContext.StoreCategories.CountAsync(x => ids.Contains(x.Id), cancellationToken);
        return count == ids.Count;
    }
}