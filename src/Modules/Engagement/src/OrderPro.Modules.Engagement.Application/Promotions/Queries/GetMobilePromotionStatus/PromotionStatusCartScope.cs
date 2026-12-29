using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Ordering.PublicApi;

namespace OrderPro.Modules.Engagement.Application.Promotions.Queries.GetMobilePromotionStatus;

internal static class PromotionStatusCartScope
{
    public static PromotionCartLine[] VendorLines(
        DiscountCandidate candidate,
        IReadOnlyList<PromotionCartLine> lines) =>
    [
        .. lines.Where(line => candidate.VendorIds.Count == 0
            || line.VendorId is Guid vendorId && candidate.VendorIds.Contains(vendorId))
    ];

    public static PromotionCartLine[] EligibleLines(
        DiscountCandidate candidate,
        IReadOnlyList<PromotionCartLine> vendorLines) =>
    [
        .. vendorLines.Where(line =>
            candidate.Scheme.Category == DiscountCategory.Volume
                ? candidate.Tiers.Any(tier => tier.ProductIds.Contains(line.ProductId))
                : (candidate.ProductIds.Count == 0 || candidate.ProductIds.Contains(line.ProductId))
                    && (candidate.CategoryIds.Count == 0
                        || line.CategoryIds.Any(candidate.CategoryIds.Contains)))
    ];

    public static long Subtotal(IReadOnlyList<PromotionCartLine> lines) =>
        lines.Sum(line => checked(line.UnitPriceMinorUnits * Math.Max(0, line.Quantity)));
}
