using OrderPro.Modules.Ordering.Application.Abstractions.Engagement;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartDiscountSuggestions;

namespace OrderPro.Modules.Ordering.UnitTests;

public sealed class CartDiscountSuggestionTests
{
    [Fact]
    public void CustomerBenefitUsesFinalCartDiscountAndPayableDifference()
    {
        CheckoutDiscountQuote baseline = Quote(subtotal: 1_000_000, discount: 100_000);
        CheckoutDiscountQuote target = Quote(subtotal: 1_500_000, discount: 250_000);

        CustomerBenefit benefit = CustomerBenefitPolicy.Calculate(target, baseline);

        Assert.Equal(150_000, benefit.IncrementalSavingsMinorUnits);
        Assert.Equal(350_000, benefit.AdditionalPayableMinorUnits);
        Assert.Equal(150_000m / 350_000m, benefit.SavingsRate);
    }

    [Fact]
    public void FreeCustomerBenefitRanksAsTheHighestEfficiency()
    {
        CheckoutDiscountQuote baseline = Quote(subtotal: 1_000_000, discount: 0);
        CheckoutDiscountQuote target = Quote(subtotal: 1_100_000, discount: 100_000);

        CustomerBenefit benefit = CustomerBenefitPolicy.Calculate(target, baseline);

        Assert.Equal(100_000, benefit.IncrementalSavingsMinorUnits);
        Assert.Equal(0, benefit.AdditionalPayableMinorUnits);
        Assert.Equal(100_000, benefit.SavingsRate);
    }

    private static CheckoutDiscountQuote Quote(long subtotal, long discount) =>
        new(subtotal, discount, subtotal - discount, []);
}
