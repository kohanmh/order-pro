using Microsoft.EntityFrameworkCore;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.Modules.Customers.Domain.Stores.StoreCategoryMemberships;
using OrderPro.Modules.Customers.Domain.Stores.StoreMethodRestrictions;
using OrderPro.Modules.Customers.Domain.Stores.StoreVendorBranches;
using OrderPro.Modules.Customers.Infrastructure.Database;

namespace OrderPro.Modules.Customers.Infrastructure.Stores.Commands;

internal sealed class StoreCommandRepository(CommandRepositoryContext<CustomersDbContext> context) : GenericCommandRepository<Store, Guid, CustomersDbContext>(context), IStoreCommandRepository
{

    public async Task<Store?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken = default) =>
        await LoadWithAsync(x => x.Id == id, x => x.CategoryMemberships, cancellationToken);

    public async Task<IReadOnlyList<Store>> GetByIdsForUpdateAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        return await LoadAsync(x => ids.Contains(x.Id), cancellationToken);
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

        List<Store> candidates = await LoadAsync(x => customerIds.Contains(x.CustomerId) && codes.Contains(x.Code), cancellationToken);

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

        var rows = await ProjectAsync(x => customerIds.Contains(x.CustomerId) && codes.Contains(x.Code), x => new { x.CustomerId, x.Code, x.Id }, cancellationToken);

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
        AddRelated(branch);

    public async Task<IReadOnlyList<StoreVendorBranch>> GetVendorBranchesByIdsAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        return await LoadRelatedAsync<StoreVendorBranch>(x => ids.Contains(x.Id), cancellationToken);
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

        List<StoreVendorBranch> candidates = await LoadRelatedAsync<StoreVendorBranch>(x => storeIds.Contains(x.StoreId) && vendorBranchIds.Contains(x.VendorBranchId), cancellationToken);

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

        List<Guid> existing = await ProjectAsync(x => ids.Contains(x.Id), x => x.Id, cancellationToken);

        return existing.ToHashSet();
    }

    public Task<StoreVendorBranch?> GetVendorBranchAsync(
        Guid storeId,
        Guid id,
        CancellationToken cancellationToken = default) =>
        SingleRelatedAsync<StoreVendorBranch>(
            x => x.Id == id && x.StoreId == storeId,
            cancellationToken);

    public async Task<IReadOnlyList<StoreVendorBranch>> ListVendorBranchesAsync(
        Guid storeId,
        CancellationToken cancellationToken = default) =>
        await LoadRelatedAsync<StoreVendorBranch>(x => x.StoreId == storeId, cancellationToken, tracked: false);

    public async Task<IReadOnlyList<(Guid StoreId, Guid VendorId)>> ListVendorKeysByStoreIdsAsync(
        IReadOnlyCollection<Guid> storeIds, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (storeIds.Count == 0)
        {
            return [];
        }

        Guid[] ids = [.. storeIds.Distinct()];
        // The import only needs uniqueness keys. Preserve the write-side transaction and
        // query filters, and leave the actual mapping entities to the existing tracked lookups.
        List<VendorAssociationKey> keys = await ProjectRelatedAsync<StoreVendorBranch, VendorAssociationKey>(
            mapping => EF.Parameter(ids).Contains(mapping.StoreId),
            mapping => new VendorAssociationKey(mapping.StoreId, mapping.VendorId), cancellationToken);
        return keys.Select(key => (key.StoreId, key.VendorId)).ToArray();
    }

    private sealed record VendorAssociationKey(Guid StoreId, Guid VendorId);

    public void RemoveVendorBranch(StoreVendorBranch branch) =>
        RemoveRelated(branch);

    public Task<bool> ExistsStoreVendorBranchAsync(Guid storeId,Guid vendorId,CancellationToken cancellationToken = default) =>
       ExistsRelatedAsync<StoreVendorBranch>(x => x.StoreId == storeId && x.VendorId == vendorId , cancellationToken);
    #endregion


    public Task<bool> ExistsForCustomerAsync(Guid storeId, Guid customerId, CancellationToken cancellationToken = default) =>
        ExistsAsync(x => x.Id == storeId && x.CustomerId == customerId, cancellationToken);

    public async Task ReplaceMethodRestrictionsAsync(
        Guid storeId,
        IReadOnlyList<Guid> paymentMethodIds,
        IReadOnlyList<Guid> deliveryMethodIds,
        CancellationToken cancellationToken = default)
    {
        List<StoreMethodRestriction> current = await LoadRelatedAsync<StoreMethodRestriction>(x => x.Scope == StoreMethodScope.Store && x.ScopeId == storeId, cancellationToken);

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
        RemoveRelatedRange(toRemove);

        var existing = current
            .Select(x => (x.Kind, x.MethodId))
            .ToHashSet();

        foreach ((StoreMethodKind kind, Guid methodId) in desired)
        {
            if (existing.Add((kind, methodId)))
            {
                AddRelated(
                    StoreMethodRestriction.Create(StoreMethodScope.Store, storeId, kind, methodId));
            }
        }
    }

    public Task<StoreCategoryMembership?> GetCategoryMembershipAsync(
        Guid storeId,
        Guid categoryId,
        CancellationToken cancellationToken = default) =>
        FirstRelatedAsync<StoreCategoryMembership>(
            x => x.StoreId == storeId && x.CategoryId == categoryId,
            cancellationToken);

    public async Task<IReadOnlyList<Guid>> GetAssignedCategoryIdsAsync(
        Guid storeId,
        CancellationToken cancellationToken = default) =>
        await ProjectRelatedAsync<StoreCategoryMembership, Guid>(x => x.StoreId == storeId, x => x.CategoryId, cancellationToken);

    public void AddCategoryMembership(StoreCategoryMembership membership) =>
        AddRelated(membership);

    public void RemoveCategoryMembership(StoreCategoryMembership membership) =>
        RemoveRelated(membership);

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
            RemoveRelated(item);
        }

        store.ReplaceCategories(categoryIds);

        foreach (StoreCategoryMembership item in store.CategoryMemberships)
        {
            if (!IsTracked(item))
            {
                AddRelated(item);
            }
        }
    }
}
