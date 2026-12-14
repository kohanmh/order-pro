namespace OrderPro.Modules.Assistant.Application.Pricing;

/// <summary>
/// Mirrors Catalog ProductDisplayPricing / TaxPolicy formulas for assistant line amounts.
/// Does not invent a discount engine — only converts confirmed list + percent into display totals.
/// </summary>
internal static class AssistantDisplayPricing
{
    internal sealed record LineAmounts(
        decimal ListedUnitPrice,
        decimal BaseUnitPrice,
        decimal DiscountUnitPrice,
        decimal FinalUnitPrice,
        decimal AmountBeforeDiscount,
        decimal DiscountAmount,
        decimal TaxAmount,
        decimal FinalAmount,
        decimal EffectiveDiscountPercent);

    internal static LineAmounts Compute(
        decimal listedUnitPrice,
        decimal taxPercent,
        decimal discountPercent,
        int quantity)
    {
        int qty = Math.Max(0, quantity);
        decimal tax = taxPercent > 0 ? taxPercent : 0m;
        decimal discount = discountPercent < 0 ? 0m : Math.Min(100m, discountPercent);
        decimal listed = listedUnitPrice < 0 ? 0m : listedUnitPrice;
        decimal baseUnit = NetFromGross(listed, tax);

        if (discount == 0m)
        {
            decimal amount = listed * qty;
            return new LineAmounts(
                listed,
                baseUnit,
                baseUnit,
                listed,
                amount,
                0m,
                Math.Max(0m, amount - baseUnit * qty),
                amount,
                0m);
        }

        decimal discountUnit = decimal.Round(
            baseUnit - discount * baseUnit / 100m,
            2,
            MidpointRounding.AwayFromZero);
        if (discountUnit < 0m)
        {
            discountUnit = 0m;
        }

        decimal finalUnit = discountUnit + CalculateLineTax(discountUnit, tax);
        decimal before = listed * qty;
        decimal finalAmount = finalUnit * qty;
        decimal discountAmount = Math.Max(0m, before - finalAmount);
        decimal taxAmount = CalculateLineTax(discountUnit, tax) * qty;

        return new LineAmounts(
            listed,
            baseUnit,
            discountUnit,
            finalUnit,
            before,
            discountAmount,
            taxAmount,
            finalAmount,
            discount);
    }

    /// <summary>
    /// Catalog list prices are tax-inclusive when <paramref name="percent"/> &gt; 0.
    /// Strip tax at 2 decimal places (AwayFromZero) — same as Catalog TaxPolicy.NetFromGross.
    /// </summary>
    internal static decimal NetFromGross(decimal grossAmount, decimal percent)
    {
        if (grossAmount <= 0 || percent <= 0)
        {
            return grossAmount < 0 ? 0m : grossAmount;
        }

        return decimal.Round(grossAmount * 100m / (100m + percent), 2, MidpointRounding.AwayFromZero);
    }

    internal static decimal CalculateLineTax(decimal taxableAmount, decimal percent)
    {
        if (taxableAmount <= 0 || percent <= 0)
        {
            return 0m;
        }

        return decimal.Round(taxableAmount * percent / 100m, 2, MidpointRounding.AwayFromZero);
    }
}
