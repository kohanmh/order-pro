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
            return "تخفیف پلکانی بدون پله فعال نیست";
        }

        IEnumerable<string> steps = tiers
            .OrderBy(tier => tier.TierOrder)
            .ThenBy(tier => tier.Id)
            .Select(tier =>
            {
                var parts = new List<string>();
                AddRangeText(parts, tier.MinQuantity, tier.MaxQuantity, "عدد");
                AddRangeText(parts, tier.MinCartons, tier.MaxCartons, "کارتن");
                AddRangeText(parts, tier.MinAmount, tier.MaxAmount, "ریال");
                string distinct = DistinctText(tier);
                if (!string.IsNullOrEmpty(distinct))
                {
                    parts.Add(distinct);
                }

                string conditions = parts.Count == 0 ? "شرایط کالا" : string.Join(" و ", parts);
                return $"{conditions}: {VolumeTierRewardText.Format(tier)}";
            });
        return $"خرید پلکانی — {string.Join("، ", steps)}";
    }

    private static void AddRangeText(List<string> parts, decimal? minimum, decimal? maximum, string unit)
    {
        if (minimum is decimal min && maximum is decimal max)
        {
            parts.Add(min == max
                ? $"دقیقاً {FormatQuantity(min)} {unit}"
                : $"{FormatQuantity(min)} تا {FormatQuantity(max)} {unit}");
            return;
        }

        if (minimum is decimal onlyMin)
        {
            parts.Add($"حداقل {FormatQuantity(onlyMin)} {unit}");
        }
        else if (maximum is decimal onlyMax)
        {
            parts.Add($"حداکثر {FormatQuantity(onlyMax)} {unit}");
        }
    }

    private static void AddRangeText(List<string> parts, int? minimum, int? maximum, string unit)
    {
        decimal? min = minimum;
        decimal? max = maximum;
        AddRangeText(parts, min, max, unit);
    }

    private static void AddRangeText(List<string> parts, long? minimum, long? maximum, string unit)
    {
        decimal? min = minimum;
        decimal? max = maximum;
        AddRangeText(parts, min, max, unit);
    }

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
