namespace OrderPro.Modules.Catalog.Domain.Products;

public static class CatalogPresentationPolicy
{
    public static bool AudienceMatches(
        IReadOnlySet<Guid> customerTargets,
        IReadOnlySet<Guid> storeTargets,
        IReadOnlySet<Guid>? customerCategories,
        IReadOnlySet<Guid>? storeCategories) =>
        (customerTargets.Count == 0 || customerCategories is not null && customerTargets.Overlaps(customerCategories))
        && (storeTargets.Count == 0 || storeCategories is not null && storeTargets.Overlaps(storeCategories));

    public static bool OfferCanBeOrdered(Product product, int vendorMinimum, bool matchingBranch, bool hasAvailableStock)
    {
        if (!matchingBranch || !hasAvailableStock)
        {
            return false;
        }

        int first = Product.FirstPackMultiple(Math.Max(product.MinOrderQuantity, vendorMinimum), product.PackSize);
        return product.MaxOrderQuantity == 0 || first <= product.MaxOrderQuantity;
    }

    public static bool ShowsCartonBadge(Product product) => product.PackSize > 1;

    public static bool ShowsBrandBadge(string? imagePath) => !string.IsNullOrWhiteSpace(imagePath);

    public static IReadOnlyList<T> RankAvailableFirst<T>(
        IEnumerable<T> source,
        Func<T, bool> available,
        Func<T, int> sortOrder,
        int limit) =>
        source.OrderByDescending(available).ThenBy(sortOrder).Take(Math.Max(0, limit)).ToArray();
}
