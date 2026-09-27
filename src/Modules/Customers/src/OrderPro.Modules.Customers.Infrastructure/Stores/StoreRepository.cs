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

    public Task<StoreVendorBranch?> GetVendorBranchAsync(
        Guid storeId,
        Guid id,
        CancellationToken cancellationToken = default) =>
        context.StoreVendorBranches.SingleOrDefaultAsync(
            x => x.Id == id && x.StoreId == storeId,
            cancellationToken);

    public void RemoveVendorBranch(StoreVendorBranch branch) =>
        context.StoreVendorBranches.Remove(branch);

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
    public async Task ReplaceMethodRestrictionsAsync(
        Guid storeId,
        IReadOnlyList<Guid> paymentMethodIds,
        IReadOnlyList<Guid> deliveryMethodIds,
        CancellationToken cancellationToken = default)
    {
        List<StoreMethodRestriction> current = await context.StoreMethodRestrictions
        .Where(x => x.Scope == StoreMethodScope.Store && x.ScopeId == storeId)
        .ToListAsync(cancellationToken);

        HashSet<(StoreMethodKind Kind, Guid MethodId)> desired = [];
        foreach (Guid id in paymentMethodIds.Where(x => x != Guid.Empty).Distinct())
        {
            desired.Add((StoreMethodKind.Payment, id));
        }
        foreach (Guid id in deliveryMethodIds.Where(x => x != Guid.Empty).Distinct())
        {
            desired.Add((StoreMethodKind.Delivery, id));
        }
        var toRemove = current
            .Where(x => !desired.Contains((x.Kind, x.MethodId)))
            .ToList();
        context.StoreMethodRestrictions.RemoveRange(toRemove);

        var existing = current
            .Select(x => (x.Kind, x.MethodId))
            .ToHashSet();

        foreach ((StoreMethodKind kind, Guid methodId) in desired)
        {
            if (existing.Add((kind, methodId)))
            {
                context.StoreMethodRestrictions.Add(
                    StoreMethodRestriction.Create(StoreMethodScope.Store, storeId, kind, methodId));
            }
        }
    }

    public Task<StoreCategoryMembership?> GetCategoryMembershipAsync(
        Guid storeId,
        Guid categoryId,
        CancellationToken cancellationToken = default) =>
        context.StoreCategoryMemberships.FirstOrDefaultAsync(
            x => x.StoreId == storeId && x.CategoryId == categoryId,
            cancellationToken);

    public async Task<IReadOnlyList<Guid>> GetAssignedCategoryIdsAsync(
        Guid storeId,
        CancellationToken cancellationToken = default) =>
        await context.StoreCategoryMemberships
            .Where(x => x.StoreId == storeId)
            .Select(x => x.CategoryId)
            .ToListAsync(cancellationToken);

    public void AddCategoryMembership(StoreCategoryMembership membership) =>
        context.StoreCategoryMemberships.Add(membership);

    public void RemoveCategoryMembership(StoreCategoryMembership membership) =>
        context.StoreCategoryMemberships.Remove(membership);
}
