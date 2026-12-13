using OrderPro.Modules.Ordering.Domain.Carts;

namespace OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartDiscountSuggestions;

/// <summary>
/// Tax-inclusive (catalog gross) money fields for suggestion cards.
/// Legacy net fields stay on the wire for older clients.
/// </summary>
internal static class DiscountSuggestionTaxAmounts
{
    internal sealed record GrossBreakdown(
        long AdditionalPurchaseGrossMinorUnits,
        long IncrementalSavingsGrossMinorUnits,
        long CartPayableDeltaGrossMinorUnits,
        long ExistingLinesIncrementalSavingsGrossMinorUnits,
        long NewItemsDiscountGrossMinorUnits,
        bool AmountsIncludeTax);

    internal sealed record AddedLine(long GrossUnitPriceMinorUnits, int AddedQuantity, decimal TaxPercent);

    internal sealed record DiscountDeltaLine(
        bool IsExisting,
        decimal TaxPercent,
        long BaselineNetDiscountMinorUnits,
        long TargetNetDiscountMinorUnits);

    public static GrossBreakdown Calculate(
        IReadOnlyList<AddedLine> addedLines,
        IReadOnlyList<DiscountDeltaLine> discountLines)
    {
        long purchaseGross = addedLines.Sum(line =>
            checked(line.GrossUnitPriceMinorUnits * (long)Math.Max(0, line.AddedQuantity)));

        long existingSavingsGross = 0;
        long newItemsDiscountGross = 0;
        foreach (DiscountDeltaLine line in discountLines)
        {
            long deltaNet = Math.Max(0, line.TargetNetDiscountMinorUnits - line.BaselineNetDiscountMinorUnits);
            if (deltaNet <= 0)
            {
                continue;
            }

            long deltaGross = TaxInclusivePricing.GrossMinorUnits(deltaNet, line.TaxPercent);
            if (line.IsExisting)
            {
                existingSavingsGross = checked(existingSavingsGross + deltaGross);
            }
            else
            {
                newItemsDiscountGross = checked(newItemsDiscountGross + deltaGross);
            }
        }

        long savingsGross = checked(existingSavingsGross + newItemsDiscountGross);
        // Shipping is outside these quotes; payable delta is purchase before discount minus savings.
        long payableDeltaGross = checked(purchaseGross - savingsGross);

        return new GrossBreakdown(
            purchaseGross,
            savingsGross,
            payableDeltaGross,
            existingSavingsGross,
            newItemsDiscountGross,
            AmountsIncludeTax: true);
    }
}
