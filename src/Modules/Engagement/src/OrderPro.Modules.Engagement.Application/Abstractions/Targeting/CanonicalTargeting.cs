using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Domain.Discounts.DiscountTiers;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Engagement.Application.Abstractions.Targeting;

internal sealed record DiscountTargetSets(
    HashSet<Guid> ProductIds,
    HashSet<Guid> CategoryIds,
    HashSet<Guid> CustomerIds,
    HashSet<Guid> CustomerCategoryIds,
    HashSet<Guid> StoreCategoryIds,
    HashSet<Guid> VendorIds)
{
    public Dictionary<Guid, int> ProductQuantities { get; init; } = [];

    public bool HasCustomerRestrictions { get; set; }

    public bool CustomerMatched { get; set; }
}

internal static class CanonicalTargeting
{
    public static Result Apply(
        Discount discount,
        IReadOnlyList<Guid>? productIds,
        IReadOnlyList<Guid>? catalogCategoryIds,
        IReadOnlyList<Guid>? customerIds,
        IReadOnlyList<Guid>? customerCategoryIds,
        IReadOnlyList<Guid>? storeCategoryIds,
        IReadOnlyList<Guid>? vendorIds) =>
        discount.ReplaceTargets(
            IdentifierNormalizer.Normalize(productIds),
            IdentifierNormalizer.Normalize(catalogCategoryIds),
            IdentifierNormalizer.Normalize(customerIds),
            IdentifierNormalizer.Normalize(customerCategoryIds),
            IdentifierNormalizer.Normalize(storeCategoryIds),
            IdentifierNormalizer.Normalize(vendorIds));

    public static string Fingerprint(
        IReadOnlyList<Guid>? productIds,
        IReadOnlyList<Guid>? catalogCategoryIds,
        IReadOnlyList<Guid>? customerIds,
        IReadOnlyList<Guid>? customerCategoryIds,
        IReadOnlyList<Guid>? storeCategoryIds,
        IReadOnlyList<Guid>? vendorIds) =>
        string.Join(
            ';',
            Join(productIds),
            Join(catalogCategoryIds),
            Join(customerIds),
            Join(customerCategoryIds),
            Join(storeCategoryIds),
            Join(vendorIds));

    public static DiscountTargetSets From(Discount discount) =>
        new DiscountTargetSets(
            discount.Products.Select(x => x.ProductId).ToHashSet(),
            discount.CatalogCategories.Select(x => x.CategoryId).ToHashSet(),
            discount.Customers.Select(x => x.CustomerId).ToHashSet(),
            discount.CustomerCategories.Select(x => x.CustomerCategoryId).ToHashSet(),
            discount.StoreCategories.Select(x => x.StoreCategoryId).ToHashSet(),
            discount.Vendors.Select(x => x.VendorId).ToHashSet())
        {
            ProductQuantities = discount.Products.ToDictionary(x => x.ProductId, x => x.Quantity)
        };

    public static bool HasUniversalAudience(DiscountCandidate candidate) =>
        (candidate.AudienceEvaluated
            ? !candidate.HasCustomerRestrictions
            : candidate.CustomerIds.Count == 0)
        && candidate.CustomerCategoryIds.Count == 0
        && candidate.StoreCategoryIds.Count == 0;

    public static DiscountCandidate ToCandidate(Discount discount) =>
        ToCandidate(discount, discount.Tiers.ToArray());

    public static DiscountCandidate ToCandidate(Discount discount, IReadOnlyList<DiscountTier> tiers)
    {
        DiscountTargetSets targets = From(discount);
        return new DiscountCandidate(
            discount,
            targets.ProductIds,
            targets.CategoryIds,
            targets.CustomerIds,
            targets.CustomerCategoryIds,
            targets.StoreCategoryIds,
            targets.VendorIds,
            tiers,
            targets.ProductQuantities);
    }

    private static string Join(IReadOnlyList<Guid>? ids) =>
        string.Join(',', IdentifierNormalizer.Normalize(ids));
}
