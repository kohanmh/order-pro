


using OrderPro.Modules.Customers.Domain.StoreCategories;
using OrderPro.Modules.Customers.Domain.Stores.StoreMethodRestrictions;
namespace OrderPro.Modules.Customers.Domain.Stores;

public static class StoreMethodPolicy
{
    public static Guid[]? Resolve(
        IReadOnlyList<StoreMethodRestriction> rows,
        Guid storeId,
        Guid[] categories,
        StoreMethodKind kind)
    {
        var direct = rows
            .Where(x => x.Scope == StoreMethodScope.Store && x.ScopeId == storeId && x.Kind == kind)
            .Select(x => x.MethodId)
            .ToHashSet();

        HashSet<Guid>? groups = null;
        if (categories.Length > 0)
        {
            groups = [];
            foreach (Guid category in categories)
            {
                Guid[] categoryMethods = rows
                    .Where(x => x.Scope == StoreMethodScope.StoreCategory && x.ScopeId == category && x.Kind == kind)
                    .Select(x => x.MethodId)
                    .ToArray();

                if (categoryMethods.Length == 0)
                {
                    groups = null;
                    break;
                }

                groups.UnionWith(categoryMethods);
            }
        }

        if (direct.Count == 0 && groups is null)
        {
            return null;
        }

        if (direct.Count == 0)
        {
            return groups!.Order().ToArray();
        }

        if (groups is null)
        {
            return direct.Order().ToArray();
        }

        return direct.Intersect(groups).Order().ToArray();
    }
}
