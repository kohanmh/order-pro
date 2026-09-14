using System.Linq.Expressions;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Engagement.Domain.Discounts;

public static class DiscountConfigurationPolicy
{
    public static Result Validate(
        DiscountCategory category,
        Guid? paymentMethodId,
        int maximumDiscountedQuantity,
        int discountedQuantity = 0)
    {
        if (category == DiscountCategory.Payment && paymentMethodId is null
            || category != DiscountCategory.Payment && paymentMethodId is not null)
        {
            return Result.Failure(DiscountErrors.InvalidPaymentMethod);
        }

        if (category != DiscountCategory.Product && maximumDiscountedQuantity > 0)
        {
            return Result.Failure(DiscountErrors.QuantityCapacityProductOnly);
        }

        if (maximumDiscountedQuantity < 0
            || discountedQuantity < 0
            || maximumDiscountedQuantity > 0 && discountedQuantity > maximumDiscountedQuantity)
        {
            return Result.Failure(DiscountErrors.InvalidQuantityCapacity);
        }

        return Result.Success();
    }
}

public static class DiscountWindowPolicy
{
    public static bool IsRunning(Discount discount, DateTime atUtc) =>
        discount.IsActive
        && (!discount.StartsAtUtc.HasValue || discount.StartsAtUtc <= atUtc)
        && (!discount.EndsAtUtc.HasValue || discount.EndsAtUtc >= atUtc);

    public static Expression<Func<Discount, bool>> RunningAt(DateTime atUtc) => discount =>
        discount.IsActive
        && (!discount.StartsAtUtc.HasValue || discount.StartsAtUtc <= atUtc)
        && (!discount.EndsAtUtc.HasValue || discount.EndsAtUtc >= atUtc);
}

public sealed record CouponValidation(bool Valid, Guid? DiscountId, string Message);

public static class CouponValidationPolicy
{
    public static CouponValidation Validate(string? code, IEnumerable<Discount> discounts, DateTime atUtc)
    {
        string normalized = (code ?? string.Empty).Trim();
        if (normalized.Length == 0)
        {
            return new CouponValidation(false, null, "Coupon code is required.");
        }

        Discount? match = discounts.FirstOrDefault(x =>
            x.IsRunning(atUtc) && string.Equals(x.Code, normalized, StringComparison.OrdinalIgnoreCase));
        return match is null
            ? new CouponValidation(false, null, "Coupon is invalid or expired.")
            : new CouponValidation(true, match.Id, $"{match.Name} is valid.");
    }
}

public static class VolumeQuantityPolicy
{
    public static int Count(Discount discount, IEnumerable<DiscountLine> lines) =>
        discount.QuantityUnit == DiscountQuantityUnit.Carton
            ? lines.Sum(x => x.PiecesPerCarton > 0 ? x.Quantity / x.PiecesPerCarton : 0)
            : lines.Sum(x => x.Quantity);

    public static string PersianUnit(Discount discount) =>
        discount.QuantityUnit == DiscountQuantityUnit.Carton ? "کارتن" : "عدد";

    public static DiscountTier? SelectTier(IEnumerable<DiscountTier> tiers, int quantity, decimal amount) =>
        tiers
            .Where(x => x.Qualifies(quantity, amount))
            .OrderByDescending(x => x.MinQuantity)
            .ThenByDescending(x => x.MinAmount)
            .ThenBy(x => x.Id)
            .FirstOrDefault();

    public static DiscountTier? NextTier(IEnumerable<DiscountTier> tiers, int quantity, decimal amount) =>
        tiers
            .Where(x => !x.Qualifies(quantity, amount) && (x.MinQuantity > quantity || x.MinAmount > amount))
            .OrderBy(x => x.MinQuantity > quantity ? x.MinQuantity - quantity : int.MaxValue)
            .ThenBy(x => x.MinAmount > amount ? x.MinAmount - amount : decimal.MaxValue)
            .ThenBy(x => x.Id)
            .FirstOrDefault();

    public static string? NextStepHint(Discount discount, IReadOnlyList<DiscountTier> tiers, int quantity, decimal amount)
    {
        DiscountTier? next = NextTier(tiers, quantity, amount);
        if (next is null)
        {
            return null;
        }

        int missingQuantity = Math.Max(0, next.MinQuantity - quantity);
        string reward = $"{next.Value:0.##}{(discount.ValueKind == PromotionValueKind.Percent ? "٪" : " ریال")}";
        return missingQuantity > 0
            ? $"{missingQuantity} {PersianUnit(discount)} دیگر تا {reward} تخفیف"
            : $"با افزایش مبلغ سبد، {reward} تخفیف";
    }

    public static string Describe(Discount discount, IReadOnlyList<DiscountTier> tiers)
    {
        string unit = PersianUnit(discount);
        string english = discount.QuantityUnit == DiscountQuantityUnit.Carton ? "cartons" : "units";
        if (tiers.Count == 0)
        {
            return $"Buy at least {discount.MinimumQuantity} {english} ({unit}) and receive {discount.Value:0.##}{(discount.ValueKind == PromotionValueKind.Percent ? "%" : " IRR")} off";
        }

        IEnumerable<string> steps = tiers.OrderBy(x => x.MinQuantity).ThenBy(x => x.MinAmount).Select(x =>
        {
            string condition = x.MaxQuantity > 0
                ? $"{x.MinQuantity} تا {x.MaxQuantity} {unit}"
                : $"از {x.MinQuantity} {unit} به بالا";
            return $"{condition}: {x.Value:0.##}{(discount.ValueKind == PromotionValueKind.Percent ? "٪" : " ریال")}";
        });

        return $"خرید پلکانی ({english}) — {string.Join("، ", steps)}";
    }
}
