namespace OrderPro.Modules.FieldSales.Domain.SalesLines;

public static class SalesLineAccessPolicy
{
    public static Guid? ResolveLineId(
        bool isAuthenticated,
        bool visitorIsActive,
        Guid? salesLineId,
        bool salesLineIsActive) =>
        isAuthenticated && visitorIsActive && salesLineId.HasValue && salesLineIsActive ? salesLineId : null;

    public static IReadOnlySet<Guid>? Resolve(
        bool isAuthenticated,
        bool hasActiveVisitor,
        bool hasActiveLine,
        IEnumerable<Guid> lineProducts,
        IReadOnlySet<Guid>? categoryProducts = null)
    {
        if (!isAuthenticated || !hasActiveVisitor || !hasActiveLine)
        {
            return categoryProducts;
        }

        var line = lineProducts.ToHashSet();
        if (line.Count == 0)
        {
            return categoryProducts;
        }

        return categoryProducts is null ? line : line.Intersect(categoryProducts).ToHashSet();
    }

    public static bool CanOrder(Guid? productId, IReadOnlySet<Guid>? allowedProducts) =>
        allowedProducts is null || productId.HasValue && allowedProducts.Contains(productId.Value);

    public static IReadOnlyList<T> Filter<T>(
        IEnumerable<T> products,
        Func<T, Guid> productId,
        IReadOnlySet<Guid>? allowedProducts) =>
        allowedProducts is null
            ? products.ToArray()
            : products.Where(x => allowedProducts.Contains(productId(x))).DistinctBy(productId).ToArray();

    public static IReadOnlySet<Guid> MembershipSet(Guid? resolvedLineId, IEnumerable<Guid> lineProducts) =>
        resolvedLineId.HasValue ? lineProducts.ToHashSet() : new HashSet<Guid>();
}
