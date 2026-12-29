using System.Globalization;
using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Domain.Discounts.DiscountTiers;

namespace OrderPro.Modules.Engagement.Application.Promotions.Queries.GetPromotions;

internal static class DiscoveryText
{
    public static string Describe(Discount discount, IReadOnlyList<DiscountTier>? tiers = null) =>
        discount.Category switch
        {
            DiscountCategory.Payment => $"{FormatRate(discount.Value)}{Unit(discount)} discount for the selected payment method",
            DiscountCategory.Volume => DescribeVolume(tiers ?? []),
            DiscountCategory.Combo when discount.ComboRules?.IsGiftChoice == true =>
                "با تکمیل شرط خرید، یکی از جوایز را انتخاب کنید",
            DiscountCategory.Combo when discount.ValueKind == PromotionValueKind.Percent =>
                $"تخفیف ترکیبی {FormatRate(discount.Value)}٪",
            DiscountCategory.Combo => $"تخفیف ترکیبی {FormatRate(discount.Value)} ریال",
            _ => $"{FormatRate(discount.Value)}{Unit(discount)} discount"
        };

    public static string Hint(Discount discount, decimal subtotal, int quantity)
    {
        if (discount.MinimumCartAmount > subtotal)
        {
            return $"Add {FormatRate(discount.MinimumCartAmount - subtotal)} more to unlock {discount.Name}";
        }

        if (discount.MinimumQuantity > quantity)
        {
            return $"Add {discount.MinimumQuantity - quantity} more units to unlock {discount.Name}";
        }

        return string.Empty;
    }

    private static string DescribeVolume(IReadOnlyList<DiscountTier> tiers)
    {
        if (tiers.Count == 0)
        {
            return "تخفیف حجمی بدون پله فعال نیست";
        }

        IEnumerable<string> steps = tiers
            .OrderBy(tier => tier.TierOrder)
            .ThenBy(tier => tier.Id)
            .Select(tier =>
            {
                string distinct = DistinctText(tier);
                if (tier.CalculationBasis == VolumeCalculationBasis.None)
                {
                    return $"{distinct}: {VolumeTierRewardText.Format(tier)}";
                }

                string unit = BasisUnit(tier.CalculationBasis);
                string min = FormatQuantity(tier.ThresholdFrom ?? 0m);
                string condition = tier.ThresholdTo is decimal max
                    ? $"{min} تا {FormatQuantity(max)} {unit}"
                    : $"از {min} {unit} به بالا";
                return string.IsNullOrEmpty(distinct)
                    ? $"{condition}: {VolumeTierRewardText.Format(tier)}"
                    : $"{condition} و {distinct}: {VolumeTierRewardText.Format(tier)}";
            });
        return $"خرید پلکانی — {string.Join("، ", steps)}";
    }

    private static string BasisUnit(VolumeCalculationBasis basis) => basis switch
    {
        VolumeCalculationBasis.Carton => "کارتن",
        VolumeCalculationBasis.Amount => "ریال",
        VolumeCalculationBasis.None => "کالای متفاوت",
        _ => "عدد"
    };

    private static string DistinctText(DiscountTier tier)
    {
        if (tier.MinDistinctProducts is int min && tier.MaxDistinctProducts is int max)
        {
            return min == max
                ? $"دقیقاً {min} کالای متفاوت"
                : $"{min} تا {max} کالای متفاوت";
        }

        if (tier.MinDistinctProducts is int onlyMin)
        {
            return $"حداقل {onlyMin} کالای متفاوت";
        }

        return tier.MaxDistinctProducts is int onlyMax
            ? $"حداکثر {onlyMax} کالای متفاوت"
            : string.Empty;
    }

    private static string FormatRate(decimal value) =>
        value.ToString("0.############################", CultureInfo.InvariantCulture);

    private static string FormatQuantity(decimal value)
    {
        string text = value.ToString("0.######", CultureInfo.InvariantCulture);
        if (text.Contains('.', StringComparison.Ordinal))
        {
            text = text.TrimEnd('0').TrimEnd('.');
        }

        return text.Length == 0 ? "0" : text;
    }

    private static string Unit(Discount discount) =>
        discount.ValueKind == PromotionValueKind.Percent ? "%" : " currency units";
}
