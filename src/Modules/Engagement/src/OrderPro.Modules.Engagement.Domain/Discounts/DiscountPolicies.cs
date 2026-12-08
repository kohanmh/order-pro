using System.Globalization;
using System.Linq.Expressions;
using System.Numerics;
using OrderPro.Modules.Engagement.Domain.Discounts.DiscountTiers;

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
    public static int Count(Discount _, IEnumerable<DiscountLine> lines) =>
        lines.Sum(x => x.Quantity);

    public static string PersianUnit(Discount discount) =>
        discount.QuantityUnit switch
        {
            DiscountQuantityUnit.Carton => "کارتن",
            DiscountQuantityUnit.Rial => "ریال",
            _ => "قوطی"
        };

    public static bool IsRial(Discount discount) =>
        discount.QuantityUnit == DiscountQuantityUnit.Rial;

    public static bool IsCarton(Discount discount) =>
        discount.QuantityUnit == DiscountQuantityUnit.Carton;

    /// <summary>Unit-aware tier qualification for one product's counted quantity.</summary>
    public static bool QualifiesTier(
        Discount discount,
        DiscountTier tier,
        int quantity,
        int piecesPerCarton,
        decimal amount) =>
        IsCarton(discount)
            ? tier.QualifiesCarton(quantity, piecesPerCarton, amount)
            : tier.Qualifies(quantity, amount);

    public static DiscountTier? SelectTier(IEnumerable<DiscountTier> tiers, int quantity, decimal amount) =>
        tiers
            .Where(x => x.Qualifies(quantity, amount))
            .OrderByDescending(x => x.MinQuantity)
            .ThenBy(x => x.Id)
            .FirstOrDefault();

    /// <summary>
    /// Unit-aware tier selection for one product. Carton bounds use rounded piece
    /// thresholds and the highest minimum wins. Prefer
    /// <see cref="SelectTierForCartonShare"/> when several products share one scheme.
    /// </summary>
    public static DiscountTier? SelectTierFor(
        Discount discount,
        IEnumerable<DiscountTier> tiers,
        int quantity,
        int piecesPerCarton,
        decimal amount) =>
        discount.QuantityUnit switch
        {
            DiscountQuantityUnit.Carton => tiers
                .Where(x => x.QualifiesCarton(quantity, piecesPerCarton, amount))
                .OrderByDescending(x => x.EffectiveMinimum)
                .ThenBy(x => x.Id)
                .FirstOrDefault(),
            DiscountQuantityUnit.Rial => tiers
                .Where(x => x.Covers(amount))
                .OrderByDescending(x => x.EffectiveMinimum)
                .ThenBy(x => x.Id)
                .FirstOrDefault(),
            _ => SelectTier(tiers, quantity, amount)
        };

    /// <summary>
    /// Carton volume schemes (percent or fixed): one tier for the exact aggregate
    /// carton share of every eligible product in the same cart scope.
    /// </summary>
    public static DiscountTier? SelectTierForCartonShare(
        Discount discount,
        IEnumerable<DiscountTier> tiers,
        BigInteger shareNumerator,
        BigInteger shareDenominator,
        decimal amount)
    {
        if (!IsCarton(discount) || shareDenominator <= 0)
        {
            return null;
        }

        return tiers
            .Where(x => x.QualifiesCartonShare(shareNumerator, shareDenominator, amount))
            .OrderByDescending(x => x.EffectiveMinimum)
            .ThenBy(x => x.Id)
            .FirstOrDefault();
    }

    /// <summary>
    /// First integer piece quantity of one product that reaches the tier minimum
    /// (before amount bounds). Null when packaging is unknown or the bound is
    /// unreachable; callers must still verify the tier maximum before suggesting it.
    /// </summary>
    public static int? FirstPiecesForTierMinimum(Discount discount, DiscountTier tier, int piecesPerCarton) =>
        IsCarton(discount)
            ? tier.FirstPiecesForMinimum(piecesPerCarton)
            : (int?)(tier.MinQuantity ?? 0);

    /// <summary>No-tier carton gate: the scheme minimum counts whole cartons per product.</summary>
    public static bool MeetsSchemeMinimum(Discount discount, int quantity, int piecesPerCarton)
    {
        if (discount.MinimumQuantity <= 0)
        {
            return true;
        }

        return IsCarton(discount)
            ? piecesPerCarton > 0
                && (Int128)quantity >= (Int128)discount.MinimumQuantity * piecesPerCarton
            : quantity >= discount.MinimumQuantity;
    }

    /// <summary>No-tier carton gate using the exact multi-product carton share.</summary>
    public static bool MeetsSchemeMinimumShare(
        Discount discount,
        BigInteger shareNumerator,
        BigInteger shareDenominator)
    {
        if (discount.MinimumQuantity <= 0)
        {
            return true;
        }

        return IsCarton(discount)
            && shareDenominator > 0
            && PositiveFractionMath.Compare(shareNumerator, shareDenominator, discount.MinimumQuantity) >= 0;
    }

    public static DiscountTier? NextTier(IEnumerable<DiscountTier> tiers, int quantity, decimal amount) =>
        tiers
            .Where(x => !x.Qualifies(quantity, amount) && x.MinQuantity > quantity)
            .OrderBy(x => x.MinQuantity > quantity ? x.MinQuantity.Value - quantity : decimal.MaxValue)
            .ThenBy(x => x.Id)
            .FirstOrDefault();

    public static string? NextStepHint(Discount discount, IReadOnlyList<DiscountTier> tiers, int quantity, decimal amount)
    {
        DiscountTier? next = NextTier(tiers, quantity, amount);
        if (next is null)
        {
            return null;
        }

        int missingQuantity = (int)Math.Max(0, (next.MinQuantity ?? 0) - quantity);
        string reward = RewardText(next);
        return missingQuantity > 0
            ? $"{missingQuantity} {PersianUnit(discount)} دیگر تا {reward} تخفیف"
            : $"با افزایش مبلغ سبد، {reward} تخفیف";
    }

    /// <summary>Carton next-step hint in orderable pieces for one product.</summary>
    public static string? NextStepHintForProduct(
        Discount discount,
        IReadOnlyList<DiscountTier> tiers,
        int quantity,
        int piecesPerCarton,
        decimal amount)
    {
        if (!IsCarton(discount))
        {
            return NextStepHint(discount, tiers, quantity, amount);
        }

        DiscountTier? next = tiers
            .Where(x => !x.QualifiesCarton(quantity, piecesPerCarton, amount))
            .Select(x => (Tier: x, Pieces: FirstPiecesForTierMinimum(discount, x, piecesPerCarton)))
            .Where(x => x.Pieces is > 0)
            .OrderBy(x => x.Pieces)
            .ThenBy(x => x.Tier.Id)
            .Select(x => x.Tier)
            .FirstOrDefault();
        if (next is null)
        {
            return null;
        }

        int? target = FirstPiecesForTierMinimum(discount, next, piecesPerCarton);
        int missing = target is { } pieces ? Math.Max(0, pieces - quantity) : 0;
        string reward = RewardText(next);
        return missing > 0
            ? $"{missing} عدد دیگر تا {reward} تخفیف"
            : $"با افزایش مبلغ سبد، {reward} تخفیف";
    }

    public static string Describe(Discount discount, IReadOnlyList<DiscountTier> tiers)
    {
        string unit = PersianUnit(discount);
        string rewardSuffix = discount.ValueKind == PromotionValueKind.Percent ? "٪" : " ریال";
        if (tiers.Count == 0)
        {
            return $"خرید حداقل {FormatQuantity(discount.MinimumQuantity)} {unit} و دریافت {discount.Value:0.##}{rewardSuffix} تخفیف";
        }

        IEnumerable<string> steps = tiers
            .OrderBy(x => x.EffectiveMinimum)
            .Select(x =>
            {
                string condition = DescribeTierCondition(discount, x, unit);
                return $"{condition}: {RewardText(x)}";
            });

        return $"خرید پلکانی ({unit}) — {string.Join("، ", steps)}";
    }

    private static string DescribeTierCondition(Discount discount, DiscountTier tier, string unit)
    {
        string min = FormatQuantity(tier.MinQuantity ?? 0);
        if (IsCarton(discount))
        {
            return tier.MaxQuantity is { } max
                ? $"{min} تا {FormatQuantity(max)} {unit}"
                : $"از {min} {unit} به بالا";
        }

        return tier.MaxQuantity is > 0
            ? $"{min} تا {FormatQuantity(tier.MaxQuantity.Value)} {unit}"
            : $"از {min} {unit} به بالا";
    }

    public static string RewardText(DiscountTier tier) => tier.RewardKind switch
    {
        VolumeTierRewardKind.FixedAmount => $"{tier.FixedAmount.GetValueOrDefault():0} ریال",
        VolumeTierRewardKind.GiftChoice => "جایزه کالایی",
        _ => $"{tier.Percent.GetValueOrDefault():0.##}٪"
    };

    /// <summary>Drops trailing zeros so 1.000000 / 9999.000000 render as 1 / 9999.</summary>
    private static string FormatQuantity(decimal value)
    {
        string text = value.ToString("0.######", CultureInfo.InvariantCulture);
        if (text.Contains('.', StringComparison.Ordinal))
        {
            text = text.TrimEnd('0').TrimEnd('.');
        }

        return text.Length == 0 ? "0" : text;
    }
}
