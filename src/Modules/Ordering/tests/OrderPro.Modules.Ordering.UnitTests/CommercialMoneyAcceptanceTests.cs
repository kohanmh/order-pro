using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.Domain.Checkout;

namespace OrderPro.Modules.Ordering.UnitTests;

public sealed class CommercialMoneyAcceptanceTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(1000)]
    public void Tax_inclusive_1000_at_10_percent_matches_checkout_preview_and_invoice(int quantity)
    {
        Assert.True(CommercialMoney.TrySettlementLine(1000, quantity, 10m, 0, "IRR", out CommercialSettlementLine line));

        long unitNet = TaxInclusivePricing.NetMinorUnits(1000, 10m);
        long subtotal = checked(unitNet * quantity);
        long tax = OrderingFactory.Value(CheckoutTaxCalculator.Calculate(subtotal, 0, 10m));
        long payable = checked(subtotal + tax);
        CartDisplayPrices cart = CartDisplayPricing.ComputeLine(1000m, quantity, 10m, 0m);

        Assert.Equal(909, unitNet);
        Assert.Equal(subtotal, line.SubtotalMinorUnits);
        Assert.Equal(tax, line.TaxMinorUnits);
        Assert.Equal(payable, line.PayableMinorUnits);
        Assert.Equal(payable, (long)cart.FinalPrice);
        Assert.Equal(quantity == 1 ? 1000 : 999_900, payable);
    }

    [Fact]
    public void Zero_tax_keeps_listed_rial_amount()
    {
        Assert.True(CommercialMoney.TrySettlementLine(1000, 1000, 0m, 0, "IRR", out CommercialSettlementLine line));
        Assert.Equal(1_000_000, line.PayableMinorUnits);
        Assert.Equal(0, line.TaxMinorUnits);
    }

    [Fact]
    public void Display_net_stays_two_decimals_and_is_not_the_payable_net()
    {
        decimal displayNet = CommercialMoney.DisplayNetFromGross(1000m, 10m);
        Assert.Equal(909.09m, displayNet);
        Assert.Equal(909, CommercialMoney.SettlementNet(1000, 10m));
        Assert.NotEqual(displayNet, CommercialMoney.SettlementNet(1000, 10m));
    }

    [Fact]
    public void Half_rial_rounds_away_from_zero_once()
    {
        Assert.Equal(2.5m, 3m * 100m / 120m);
        Assert.Equal(3, CommercialMoney.SettlementNet(3, 20m));
        Assert.Equal(909.10m, CommercialMoney.DisplayNetFromGross(1000.01m, 10m));
    }

    [Fact]
    public void Zero_and_full_percent_discounts_and_fixed_cap()
    {
        Assert.True(CommercialMoney.TryPercentDiscount(909, 0m, out long none));
        Assert.Equal(0, none);
        Assert.True(CommercialMoney.TryPercentDiscount(909, 100m, out long full));
        Assert.Equal(909, full);
        Assert.True(CommercialMoney.TryCapFixed(2_000, 909, out long capped));
        Assert.Equal(909, capped);

        Assert.True(CommercialMoney.TrySettlementLine(1000, 1, 10m, 909, "IRR", out CommercialSettlementLine free));
        Assert.Equal(0, free.PayableMinorUnits);
        Assert.Equal(0, free.TaxMinorUnits);
    }

    [Fact]
    public void Unequal_weights_allocate_the_remainder_by_fraction_then_index()
    {
        Assert.True(CommercialMoney.TryAllocateByWeight(10, [1, 2, 3], out long[] parts));
        Assert.Equal([2L, 3L, 5L], parts);
        Assert.Equal(10, parts.Sum());
        Assert.All(parts, part => Assert.InRange(part, 0, 10));

        Assert.True(CommercialMoney.TryAllocateByWeight(1, [1, 1], out long[] tie));
        Assert.Equal([1L, 0L], tie);
    }

    [Fact]
    public void Zero_weight_and_overflow_and_foreign_currency_are_rejected()
    {
        Assert.False(CommercialMoney.TryAllocateByWeight(5, [0, 0], out _));
        Assert.False(CommercialMoney.TryAllocateByWeight(long.MaxValue, [long.MaxValue, 1], out _));
        Assert.False(CommercialMoney.TrySettlementLine(1000, 1, 10m, 0, "IRT", out _));
        Assert.False(CommercialMoney.TryWholeMinorUnits(1000.5m, out _));
        Assert.False(CommercialMoney.TryTaxAfterDiscount(100, 101, 10m, out _));
    }

    [Fact]
    public void Large_rial_amount_stays_exact_and_toman_is_not_a_settlement_input()
    {
        const long unit = 9_000_000_000L;
        Assert.True(CommercialMoney.TrySettlementLine(unit, 2, 0m, 0, "IRR", out CommercialSettlementLine line));
        Assert.Equal(18_000_000_000L, line.PayableMinorUnits);
        Assert.False(CommercialMoney.IsSettlementCurrency("TOMAN"));
    }

    [Fact]
    public void Allowed_catalog_display_difference_for_1170000_at_7_percent()
    {
        CommercialDisplayPrices display = CommercialMoney.DisplayUnit(1_170_000m, 7m, 0m);
        Assert.Equal(1_093_457.94m, display.BasePrice);
        Assert.Equal(1_170_000m, display.FinalPrice);

        Assert.True(CommercialMoney.TrySettlementLine(1_170_000, 1, 7m, 0, "IRR", out CommercialSettlementLine payable));
        Assert.Equal(1_093_458, payable.UnitNetMinorUnits);
        Assert.Equal(1_170_000, payable.PayableMinorUnits);
    }
}
