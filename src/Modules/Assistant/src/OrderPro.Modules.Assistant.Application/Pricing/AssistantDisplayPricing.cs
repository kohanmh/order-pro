using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Assistant.Application.Pricing;

/// <summary>
/// Catalog display formulas for assistant cards. Payable reports use
/// <see cref="CommercialMoney"/> settlement, not these display amounts.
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
        CommercialDisplayPrices unit = CommercialMoney.DisplayUnit(listedUnitPrice, tax, discount);
        decimal listed = unit.Price;
        decimal baseUnit = unit.BasePrice;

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

        decimal discountUnit = unit.DiscountPrice;
        decimal finalUnit = unit.FinalPrice;
        decimal before = listed * qty;
        decimal finalAmount = finalUnit * qty;
        decimal discountAmount = Math.Max(0m, before - finalAmount);
        decimal taxAmount = CommercialMoney.DisplayTax(discountUnit, tax) * qty;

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

    internal static decimal NetFromGross(decimal grossAmount, decimal percent) =>
        CommercialMoney.DisplayNetFromGross(grossAmount, percent);

    internal static decimal CalculateLineTax(decimal taxableAmount, decimal percent) =>
        CommercialMoney.DisplayTax(taxableAmount, percent);
}
