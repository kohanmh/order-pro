using OrderPro.Modules.Ordering.Application.Abstractions.Engagement;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartDiscountSuggestions;
using OrderPro.Modules.Ordering.Domain.Checkout;
using OrderPro.Modules.Ordering.UnitTests;

namespace OrderPro.Modules.Ordering.UnitTests.Carts;

public sealed class DiscountSuggestionQuoteTaxTests
{
    [Fact]
    public void Tax_and_payable_match_checkout_calculator_for_quoted_lines()
    {
        var itemId = Guid.NewGuid();
        const long unitNet = 1_000_000;
        const int quantity = 2;
        const long discount = 100_000;
        const decimal taxPercent = 10m;
        long subtotal = unitNet * quantity;
        long expectedTax = OrderingFactory.Value(
            CheckoutTaxCalculator.Calculate(subtotal, discount, taxPercent));

        var quote = new CheckoutDiscountQuote(
            subtotal,
            discount,
            subtotal - discount,
            [
                new AppliedCheckoutDiscount(
                    Guid.NewGuid(),
                    "طرح",
                    "D1",
                    discount,
                    0,
                    [new DiscountAllocation(itemId, discount)])
            ]);

        DiscountSuggestionQuoteTax.Breakdown breakdown = DiscountSuggestionQuoteTax.Calculate(
            quote,
            [new DiscountSuggestionQuoteTax.Line(itemId, quantity, unitNet, taxPercent)]);

        Assert.Equal(expectedTax, breakdown.TaxMinorUnits);
        Assert.Equal(quote.TotalMinorUnits + expectedTax, breakdown.PayableMinorUnits);
    }

    [Fact]
    public void Additional_tax_is_the_difference_between_proposed_and_current_carts()
    {
        var itemId = Guid.NewGuid();
        DiscountSuggestionQuoteTax.Breakdown current = DiscountSuggestionQuoteTax.Calculate(
            new CheckoutDiscountQuote(1_000_000, 0, 1_000_000, []),
            [new DiscountSuggestionQuoteTax.Line(itemId, 1, 1_000_000, 10m)]);
        DiscountSuggestionQuoteTax.Breakdown proposed = DiscountSuggestionQuoteTax.Calculate(
            new CheckoutDiscountQuote(
                2_000_000,
                100_000,
                1_900_000,
                [
                    new AppliedCheckoutDiscount(
                        Guid.NewGuid(),
                        "طرح",
                        "D1",
                        100_000,
                        0,
                        [new DiscountAllocation(itemId, 100_000)])
                ]),
            [new DiscountSuggestionQuoteTax.Line(itemId, 2, 1_000_000, 10m)]);

        Assert.Equal(100_000, current.TaxMinorUnits);
        Assert.Equal(190_000, proposed.TaxMinorUnits);
        Assert.Equal(90_000, proposed.TaxMinorUnits - current.TaxMinorUnits);
        Assert.Equal(
            990_000,
            proposed.PayableMinorUnits - current.PayableMinorUnits);
    }
}
