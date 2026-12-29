using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Catalog.Domain.Products;

public static class CatalogPresentationPolicy
{
    /// <summary>Storefront purchase bounds. Both product and offer minima are required.</summary>
    public static OrderQuantityDecision DescribeStorefrontQuantity(
        int productMinimum,
        int? offerMinimum,
        int productMaximum,
        int packSize) =>
        OrderQuantityMath.Describe(
            productMinimum,
            offerMinimum,
            productMaximum,
            offerMaximum: null,
            packSize,
            OrderMinimumCombination.Simultaneous);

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

        OrderQuantityDecision bounds = DescribeStorefrontQuantity(
            product.MinOrderQuantity,
            vendorMinimum > 0 ? vendorMinimum : null,
            product.MaxOrderQuantity,
            product.PackSize);
        return bounds.CanPurchase;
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
