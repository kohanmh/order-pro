using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Engagement;
using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.Domain.Checkout;

namespace OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartDiscountSuggestions;

/// <summary>
/// Tax and goods payable for a quoted cart, using the same checkout tax
/// calculator. Shipping and payment fees are excluded.
/// </summary>
internal static class DiscountSuggestionQuoteTax
{
    internal sealed record Line(
        Guid ItemId,
        int Quantity,
        long UnitNetMinorUnits,
        decimal TaxPercent);

    internal sealed record Breakdown(
        long TaxMinorUnits,
        long PayableMinorUnits);

    public static Breakdown Calculate(
        CheckoutDiscountQuote quote,
        IReadOnlyList<Line> lines)
    {
        var allocations = quote.Applied
            .SelectMany(discount => discount.Allocations)
            .GroupBy(allocation => allocation.ItemId)
            .ToDictionary(group => group.Key, group => group.Sum(item => item.AmountMinorUnits));

        long taxTotal = 0;
        foreach (Line line in lines)
        {
            if (line.Quantity <= 0 || line.UnitNetMinorUnits <= 0)
            {
                continue;
            }

            long subtotal = checked(line.UnitNetMinorUnits * line.Quantity);
            long discount = allocations.GetValueOrDefault(line.ItemId);
            if (discount < 0)
            {
                discount = 0;
            }

            if (discount > subtotal)
            {
                discount = subtotal;
            }

            Result<long> tax = CheckoutTaxCalculator.Calculate(subtotal, discount, line.TaxPercent);
            if (tax.IsFailure)
            {
                continue;
            }

            taxTotal = checked(taxTotal + tax.Value);
        }

        return new Breakdown(taxTotal, checked(quote.TotalMinorUnits + taxTotal));
    }

    public static Line FromCandidate(Candidate candidate, int quantity, long unitGrossMinorUnits) =>
        new(
            candidate.ItemId,
            quantity,
            TaxInclusivePricing.NetMinorUnits(unitGrossMinorUnits, candidate.Facts.TaxPercent),
            candidate.Facts.TaxPercent);
}
