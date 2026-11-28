
using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.Domain.Checkout;

namespace OrderPro.Modules.Ordering.UnitTests;

public sealed class TaxInclusivePricingTests
{
    [Fact]
    public void Net_strips_5_percent_from_tax_inclusive_list_unit()
    {
        // 8_000_000 inclusive @ 5% → exclusive 7_619_048
        Assert.Equal(7_619_048, TaxInclusivePricing.NetMinorUnits(8_000_000, 5m));
    }

    [Fact]
    public void Zero_tax_keeps_gross()
    {
        Assert.Equal(8_000_000, TaxInclusivePricing.NetMinorUnits(8_000_000, 0m));
    }

    [Fact]
    public void Checkout_tax_on_net_after_ceiling_matches_strip_first_model()
    {
        // 7 × 8M inclusive, 5% tax, 11% with 5M ceiling on exclusive base
        long netUnit = TaxInclusivePricing.NetMinorUnits(8_000_000, 5m);
        long netSubtotal = checked(netUnit * 7);
        Assert.Equal(53_333_336, netSubtotal);

        long uncapped = (long)decimal.Round(netSubtotal * 11m / 100m, 0, MidpointRounding.AwayFromZero);
        Assert.Equal(5_866_667, uncapped);
        long discount = Math.Min(uncapped, 5_000_000);

        long tax = OrderingFactory.Value(CheckoutTaxCalculator.Calculate(netSubtotal, discount, 5m));
        long total = checked(netSubtotal - discount + tax);

        Assert.Equal(5_000_000, discount);
        Assert.Equal(2_416_667, tax);
        Assert.Equal(50_750_003, total);
    }
}
