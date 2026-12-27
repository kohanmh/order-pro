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
                string unit = BasisUnit(tier.CalculationBasis);
                string min = FormatQuantity(tier.ThresholdFrom);
                string condition = tier.ThresholdTo is decimal max
                    ? $"{min} تا {FormatQuantity(max)} {unit}"
                    : $"از {min} {unit} به بالا";
                return $"{condition}: {VolumeTierRewardText.Format(tier)}";
            });
        return $"خرید پلکانی — {string.Join("، ", steps)}";
    }

    private static string BasisUnit(VolumeCalculationBasis basis) => basis switch
    {
        VolumeCalculationBasis.Carton => "کارتن",
        VolumeCalculationBasis.Amount => "ریال",
        _ => "عدد"
    };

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
