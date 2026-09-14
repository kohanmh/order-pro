using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.Modules.Customers.Infrastructure.Database;

namespace OrderPro.Modules.Customers.Infrastructure.Stores;

internal sealed class StoreRepository(CustomersDbContext context) : IStoreRepository
{
    public async Task<Store?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        await context.Stores.FindAsync([id], cancellationToken);

    public async Task<Store?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken = default) =>
        await context.Stores
            .Include(x => x.CategoryMemberships)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public void Insert(Store store) =>
        context.Stores.Add(store);

    public void InsertVendorBranch(StoreVendorBranch branch) =>
        context.StoreVendorBranches.Add(branch);

    public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.Stores.AnyAsync(x => x.Id == id, cancellationToken);

    public Task<bool> ExistsForCustomerAsync(Guid storeId, Guid customerId, CancellationToken cancellationToken = default) =>
        context.Stores.AnyAsync(x => x.Id == storeId && x.CustomerId == customerId, cancellationToken);

    public async Task<IReadOnlyList<StoreCustomerLink>> GetLinksAsync(
        IReadOnlyCollection<Guid> storeIds,
        CancellationToken cancellationToken = default)
    {
        if (storeIds.Count == 0)
        {
            return [];
        }

        return await context.Stores
            .AsNoTracking()
            .Where(x => storeIds.Contains(x.Id))
            .Select(x => new StoreCustomerLink(x.Id, x.CustomerId))
            .ToListAsync(cancellationToken);
    }

    public void SetOriginalRowVersion(Store store, byte[] rowVersion) =>
        context.Entry(store).Property(x => x.RowVersion).OriginalValue = rowVersion;

    public async Task ReplaceMethodRestrictionsAsync(
        Guid storeId,
        IReadOnlyList<Guid> paymentMethodIds,
        IReadOnlyList<Guid> deliveryMethodIds,
        CancellationToken cancellationToken = default)
    {
        List<StoreMethodRestriction> old = await context.StoreMethodRestrictions
            .Where(x => x.Scope == StoreMethodScope.Store && x.ScopeId == storeId)
            .ToListAsync(cancellationToken);

        context.StoreMethodRestrictions.RemoveRange(old);

        foreach (Guid methodId in paymentMethodIds.Where(x => x != Guid.Empty).Distinct())
        {
            context.StoreMethodRestrictions.Add(
                StoreMethodRestriction.Create(StoreMethodScope.Store, storeId, StoreMethodKind.Payment, methodId));
        }

        foreach (Guid methodId in deliveryMethodIds.Where(x => x != Guid.Empty).Distinct())
        {
            context.StoreMethodRestrictions.Add(
                StoreMethodRestriction.Create(StoreMethodScope.Store, storeId, StoreMethodKind.Delivery, methodId));
        }
    }
}
