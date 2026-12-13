using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartDiscountSuggestions;
using OrderPro.Modules.Ordering.Domain.Carts;

namespace OrderPro.Modules.Ordering.UnitTests.Carts;

public sealed class DiscountSuggestionTaxAmountsTests
{
    [Fact]
    public void Gross_purchase_and_payable_use_catalog_tax_inclusive_prices()
    {
        // Observed Golpakhsh case: list 2_350_000 with tax, 50% offer → 1_175_000 with tax.
        // Net of discounted gross must not be shown as the tax-inclusive cart delta.
        const long listGross = 2_350_000;
        const long offerGross = 1_175_000;
        long netOfOffer = TaxInclusivePricing.NetMinorUnits(offerGross, 10m);
        Assert.Equal(1_068_182, netOfOffer);

        DiscountSuggestionTaxAmounts.GrossBreakdown gross = DiscountSuggestionTaxAmounts.Calculate(
            [new DiscountSuggestionTaxAmounts.AddedLine(listGross, 1, 10m)],
            [
                new DiscountSuggestionTaxAmounts.DiscountDeltaLine(
                    IsExisting: false,
                    TaxPercent: 10m,
                    BaselineNetDiscountMinorUnits: 0,
                    TargetNetDiscountMinorUnits: TaxInclusivePricing.NetMinorUnits(offerGross, 10m))
            ]);

        Assert.Equal(listGross, gross.AdditionalPurchaseGrossMinorUnits);
        Assert.Equal(offerGross, gross.NewItemsDiscountGrossMinorUnits);
        Assert.Equal(listGross - offerGross, gross.CartPayableDeltaGrossMinorUnits);
        Assert.NotEqual(netOfOffer, gross.CartPayableDeltaGrossMinorUnits);
        Assert.True(gross.AmountsIncludeTax);
    }
}
