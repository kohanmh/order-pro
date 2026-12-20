using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Customers.Domain.StoreCategories;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.Modules.Customers.Domain.Stores.StoreMethodRestrictions;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Customers.Infrastructure.Database;

namespace OrderPro.Modules.Customers.Infrastructure.StoreCategories.Commands;

internal sealed class StoreCategoryCommandRepository(CustomersDbContext dbContext) : GenericCommandRepository<StoreCategory, Guid, CustomersDbContext>(dbContext), IStoreCategoryCommandRepository
{

    public async Task<bool> IsNameUniqueAsync(string name, Guid excludeId, CancellationToken cancellationToken)
    {
        return !await Entities
            .AnyAsync(c => (excludeId == Guid.Empty || c.Id != excludeId) && c.Name == name, cancellationToken);
    }

    public async Task<bool> HasDefaultCategoryAsync(Guid excludeId, CancellationToken cancellationToken)
    {
        return await Entities
            .AnyAsync(c => c.IsDefault && c.Id != excludeId, cancellationToken);
    }

    public async Task<bool> ExistAllAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
    {
        if (ids.Count == 0)
        {
            return true;
        }

        int count = await Entities.CountAsync(x => ids.Contains(x.Id), cancellationToken);
        return count == ids.Count;
    }

    public async Task ReplaceMethodRestrictionsAsync(
        Guid categoryId,
        IReadOnlyList<Guid> paymentMethodIds,
        IReadOnlyList<Guid> deliveryMethodIds,
        CancellationToken cancellationToken)
    {
        List<StoreMethodRestriction> current = await Set<StoreMethodRestriction>()
            .Where(x => x.Scope == StoreMethodScope.StoreCategory && x.ScopeId == categoryId)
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

        Set<StoreMethodRestriction>().RemoveRange(
            current.Where(x => !desired.Contains((x.Kind, x.MethodId))));

        var existing = current.Select(x => (x.Kind, x.MethodId)).ToHashSet();
        foreach ((StoreMethodKind kind, Guid methodId) in desired)
        {
            if (existing.Add((kind, methodId)))
            {
                Set<StoreMethodRestriction>().Add(
                    StoreMethodRestriction.Create(StoreMethodScope.StoreCategory, categoryId, kind, methodId));
            }
        }
    }
}
