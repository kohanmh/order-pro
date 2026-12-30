using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Customers.Domain.StoreCategories;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.Modules.Customers.Domain.Stores.StoreMethodRestrictions;
using OrderPro.Modules.Customers.Infrastructure.Database;

namespace OrderPro.Modules.Customers.Infrastructure.StoreCategories.Commands;

internal sealed class StoreCategoryCommandRepository(CommandRepositoryContext<CustomersDbContext> dbContext) : GenericCommandRepository<StoreCategory, Guid, CustomersDbContext>(dbContext), IStoreCategoryCommandRepository
{

    public async Task<bool> IsNameUniqueAsync(string name, Guid excludeId, CancellationToken cancellationToken)
    {
        string normalized = name.Trim();
        return !await ExistsAsync(c => (excludeId == Guid.Empty || c.Id != excludeId) && c.Name == normalized, cancellationToken);
    }

    public async Task<bool> HasDefaultCategoryAsync(Guid excludeId, CancellationToken cancellationToken)
    {
        return await ExistsAsync(c => c.IsDefault && c.Id != excludeId, cancellationToken);
    }

    public async Task<bool> ExistAllAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
    {
        if (ids.Count == 0)
        {
            return true;
        }

        int count = await CountAsync(x => ids.Contains(x.Id), cancellationToken);
        return count == ids.Count;
    }

    public async Task ReplaceMethodRestrictionsAsync(
        Guid categoryId,
        IReadOnlyList<Guid> paymentMethodIds,
        IReadOnlyList<Guid> deliveryMethodIds,
        CancellationToken cancellationToken)
    {
        List<StoreMethodRestriction> current = await LoadRelatedAsync<StoreMethodRestriction>(x => x.Scope == StoreMethodScope.StoreCategory && x.ScopeId == categoryId, cancellationToken);

        HashSet<(StoreMethodKind Kind, Guid MethodId)> desired = [];
        foreach (Guid id in paymentMethodIds.Where(x => x != Guid.Empty).Distinct())
        {
            desired.Add((StoreMethodKind.Payment, id));
        }

        foreach (Guid id in deliveryMethodIds.Where(x => x != Guid.Empty).Distinct())
        {
            desired.Add((StoreMethodKind.Delivery, id));
        }

        RemoveRelatedRange(
            current.Where(x => !desired.Contains((x.Kind, x.MethodId))));

        var existing = current.Select(x => (x.Kind, x.MethodId)).ToHashSet();
        foreach ((StoreMethodKind kind, Guid methodId) in desired)
        {
            if (existing.Add((kind, methodId)))
            {
                AddRelated(
                    StoreMethodRestriction.Create(StoreMethodScope.StoreCategory, categoryId, kind, methodId));
            }
        }
    }
}
