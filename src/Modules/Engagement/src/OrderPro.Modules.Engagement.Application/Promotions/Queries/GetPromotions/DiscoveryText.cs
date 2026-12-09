using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Domain.Discounts.DiscountTiers;
using System.Globalization;

namespace OrderPro.Modules.Engagement.Application.Promotions.Queries.GetPromotions;

internal static class DiscoveryText
{
    public static string Describe(Discount discount, IReadOnlyList<DiscountTier>? tiers = null) =>
        discount.Category switch
        {
            DiscountCategory.Payment => $"{FormatRate(discount.Value)}{Unit(discount)} discount for the selected payment method",
            DiscountCategory.Volume => VolumeQuantityPolicy.Describe(discount, tiers ?? []),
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

    private static string FormatRate(decimal value) =>
        value.ToString("0.############################", CultureInfo.InvariantCulture);

    private static string Unit(Discount discount) =>
        discount.ValueKind == PromotionValueKind.Percent ? "%" : " currency units";
}
