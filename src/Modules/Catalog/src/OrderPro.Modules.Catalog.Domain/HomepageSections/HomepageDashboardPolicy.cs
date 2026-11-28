using OrderPro.Modules.Catalog.Domain.HomepageSections.HomepageAudienceRestrictions;
namespace OrderPro.Modules.Catalog.Domain.HomepageSections;

public static class HomepageDashboardPolicy
{
    public static bool AudienceMatches(
        Guid sectionId,
        IEnumerable<HomepageAudienceRestriction> restrictions,
        Guid customerId,
        IReadOnlyCollection<Guid> customerCategories,
        IReadOnlyCollection<Guid> storeCategories)
    {
        HomepageAudienceRestriction[] rules = restrictions.Where(x => x.SectionId == sectionId).ToArray();
        if (rules.Length == 0)
        {
            return true;
        }

        return rules.Any(x => x.Kind == HomepageAudienceKind.Customer && x.AudienceId == customerId)
            || rules.Any(x => x.Kind == HomepageAudienceKind.CustomerCategory && customerCategories.Contains(x.AudienceId))
            || rules.Any(x => x.Kind == HomepageAudienceKind.StoreCategory && storeCategories.Contains(x.AudienceId));
    }

    public static IReadOnlyList<T> Curated<T>(
        IEnumerable<T> products,
        Func<T, bool> belongsToActiveStore,
        Func<T, bool> hasStock,
        int maximum,
        bool requireStock = true) =>
        products.Where(belongsToActiveStore).Where(x => !requireStock || hasStock(x)).Take(Math.Max(0, maximum)).ToArray();

    public static DateTime? EffectiveExpiration(
        HomepageSection section,
        IEnumerable<DateTime?> activeDiscountEnds) =>
        section.EndsAtUtc ?? activeDiscountEnds.Where(x => x.HasValue).Select(x => x!.Value).Order().Cast<DateTime?>().FirstOrDefault();

    public static bool DiscountIsActive(
        bool enabled,
        decimal? remainingQuantity,
        DateTime? starts,
        DateTime? ends,
        DateTime now) =>
        enabled
        && (!remainingQuantity.HasValue || remainingQuantity > 0)
        && (!starts.HasValue || starts <= now)
        && (!ends.HasValue || ends >= now);

    public static IReadOnlyDictionary<Guid, int> CartQuantities(
        Guid activeStore,
        IEnumerable<(Guid StoreId, Guid ProductId, int Quantity)> rows) =>
        rows.Where(x => x.StoreId == activeStore).GroupBy(x => x.ProductId).ToDictionary(x => x.Key, x => x.Sum(v => v.Quantity));
}
