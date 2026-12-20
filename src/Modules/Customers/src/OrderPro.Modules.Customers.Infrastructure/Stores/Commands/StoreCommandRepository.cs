using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.Modules.Customers.Domain.Stores.StoreCategoryMemberships;
using OrderPro.Modules.Customers.Domain.Stores.StoreMethodRestrictions;
using OrderPro.Modules.Customers.Domain.Stores.StoreVendorBranches;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Customers.Infrastructure.Database;

namespace OrderPro.Modules.Customers.Infrastructure.Stores.Commands;

internal sealed class StoreCommandRepository(CustomersDbContext context) : GenericCommandRepository<Store, Guid, CustomersDbContext>(context), IStoreCommandRepository
{

    public async Task<Store?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken = default) =>
        await Entities
            .Include(x => x.CategoryMemberships)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Store>> GetByIdsForUpdateAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        return await Entities
            .Where(x => ids.Contains(x.Id))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Store>> GetByCustomerCodePairsForUpdateAsync(
        IReadOnlyCollection<(Guid CustomerId, string Code)> pairs,
        CancellationToken cancellationToken = default)
    {
        if (pairs.Count == 0)
        {
            return [];
        }

        Guid[] customerIds = [.. pairs.Select(pair => pair.CustomerId).Distinct()];
        string[] codes = [.. pairs.Select(pair => pair.Code).Distinct(StringComparer.Ordinal)];

        List<Store> candidates = await Entities
            .Where(x => customerIds.Contains(x.CustomerId) && codes.Contains(x.Code))
            .ToListAsync(cancellationToken);

        HashSet<(Guid CustomerId, string Code)> wanted = [.. pairs];
        return [.. candidates.Where(x => wanted.Contains((x.CustomerId, x.Code)))];
    }

    public async Task<IReadOnlyDictionary<(Guid CustomerId, string Code), Guid>> GetCustomerCodeOwnersAsync(
        IReadOnlyCollection<(Guid CustomerId, string Code)> pairs,
        CancellationToken cancellationToken = default)
    {
        if (pairs.Count == 0)
        {
            return new Dictionary<(Guid CustomerId, string Code), Guid>();
        }

        Guid[] customerIds = [.. pairs.Select(pair => pair.CustomerId).Distinct()];
        string[] codes = [.. pairs.Select(pair => pair.Code).Distinct(StringComparer.Ordinal)];

        var rows = await Entities
            .AsNoTracking()
            .Where(x => customerIds.Contains(x.CustomerId) && codes.Contains(x.Code))
            .Select(x => new { x.CustomerId, x.Code, x.Id })
            .ToListAsync(cancellationToken);

        HashSet<(Guid CustomerId, string Code)> wanted = [.. pairs];
        return rows
            .Where(x => wanted.Contains((x.CustomerId, x.Code)))
            .GroupBy(x => (x.CustomerId, x.Code))
            .ToDictionary(g => g.Key, g => g.First().Id);
    }

    public void SetOriginalRowVersion(Store store, byte[] rowVersion) =>
        SetOriginalValue(store, x => x.RowVersion, rowVersion);

    #region StoreVendorBranches
    public void InsertVendorBranch(StoreVendorBranch branch) =>
        Set<StoreVendorBranch>().Add(branch);

    public async Task<IReadOnlyList<StoreVendorBranch>> GetVendorBranchesByIdsAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        return await Set<StoreVendorBranch>()
            .Where(x => ids.Contains(x.Id))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<StoreVendorBranch>> GetVendorBranchesByPairsAsync(
        IReadOnlyCollection<(Guid StoreId, Guid VendorBranchId)> pairs,
        CancellationToken cancellationToken = default)
    {
        if (pairs.Count == 0)
        {
            return [];
        }

        Guid[] storeIds = [.. pairs.Select(pair => pair.StoreId).Distinct()];
        Guid[] vendorBranchIds = [.. pairs.Select(pair => pair.VendorBranchId).Distinct()];

        List<StoreVendorBranch> candidates = await Set<StoreVendorBranch>()
            .Where(x => storeIds.Contains(x.StoreId) && vendorBranchIds.Contains(x.VendorBranchId))
            .ToListAsync(cancellationToken);

        HashSet<(Guid StoreId, Guid VendorBranchId)> wanted = [.. pairs];
        return [.. candidates.Where(x => wanted.Contains((x.StoreId, x.VendorBranchId)))];
    }

    public async Task<IReadOnlySet<Guid>> GetExistingIdsAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0)
        {
            return new HashSet<Guid>();
        }

        List<Guid> existing = await Entities
            .AsNoTracking()
            .Where(x => ids.Contains(x.Id))
            .Select(x => x.Id)
            .ToListAsync(cancellationToken);

        return existing.ToHashSet();
    }

    public Task<StoreVendorBranch?> GetVendorBranchAsync(
        Guid storeId,
        Guid id,
        CancellationToken cancellationToken = default) =>
        Set<StoreVendorBranch>().SingleOrDefaultAsync(
            x => x.Id == id && x.StoreId == storeId,
            cancellationToken);

    public async Task<IReadOnlyList<StoreVendorBranch>> ListVendorBranchesAsync(
        Guid storeId,
        CancellationToken cancellationToken = default) =>
        await Set<StoreVendorBranch>()
            .AsNoTracking()
            .Where(x => x.StoreId == storeId)
            .ToListAsync(cancellationToken);

    public void RemoveVendorBranch(StoreVendorBranch branch) =>
        Set<StoreVendorBranch>().Remove(branch);

    public Task<bool> ExistsStoreVendorBranchAsync(Guid storeId,Guid vendorId,CancellationToken cancellationToken = default) =>
       Set<StoreVendorBranch>().AnyAsync(x => x.StoreId == storeId && x.VendorId == vendorId , cancellationToken);
    #endregion


    public Task<bool> ExistsForCustomerAsync(Guid storeId, Guid customerId, CancellationToken cancellationToken = default) =>
        Entities.AnyAsync(x => x.Id == storeId && x.CustomerId == customerId, cancellationToken);

    public async Task ReplaceMethodRestrictionsAsync(
        Guid storeId,
        IReadOnlyList<Guid> paymentMethodIds,
        IReadOnlyList<Guid> deliveryMethodIds,
        CancellationToken cancellationToken = default)
    {
        List<StoreMethodRestriction> current = await Set<StoreMethodRestriction>()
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
        Set<StoreMethodRestriction>().RemoveRange(toRemove);

        var existing = current
            .Select(x => (x.Kind, x.MethodId))
            .ToHashSet();

        foreach ((StoreMethodKind kind, Guid methodId) in desired)
        {
            if (existing.Add((kind, methodId)))
            {
                Set<StoreMethodRestriction>().Add(
                    StoreMethodRestriction.Create(StoreMethodScope.Store, storeId, kind, methodId));
            }
        }
    }

    public Task<StoreCategoryMembership?> GetCategoryMembershipAsync(
        Guid storeId,
        Guid categoryId,
        CancellationToken cancellationToken = default) =>
        Set<StoreCategoryMembership>().FirstOrDefaultAsync(
            x => x.StoreId == storeId && x.CategoryId == categoryId,
            cancellationToken);

    public async Task<IReadOnlyList<Guid>> GetAssignedCategoryIdsAsync(
        Guid storeId,
        CancellationToken cancellationToken = default) =>
        await Set<StoreCategoryMembership>()
            .Where(x => x.StoreId == storeId)
            .Select(x => x.CategoryId)
            .ToListAsync(cancellationToken);

    public void AddCategoryMembership(StoreCategoryMembership membership) =>
        Set<StoreCategoryMembership>().Add(membership);

    public void RemoveCategoryMembership(StoreCategoryMembership membership) =>
        Set<StoreCategoryMembership>().Remove(membership);

    public void ReplaceCategories(Store store, IReadOnlyList<Guid> categoryIds)
    {
        var desired = categoryIds
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToHashSet();

        foreach (StoreCategoryMembership item in store.CategoryMemberships
            .Where(x => !desired.Contains(x.CategoryId))
            .ToList())
        {
            Set<StoreCategoryMembership>().Remove(item);
        }

        store.ReplaceCategories(categoryIds);

        foreach (StoreCategoryMembership item in store.CategoryMemberships)
        {
            if (!IsTracked(item))
            {
                Set<StoreCategoryMembership>().Add(item);
            }
        }
    }
}
