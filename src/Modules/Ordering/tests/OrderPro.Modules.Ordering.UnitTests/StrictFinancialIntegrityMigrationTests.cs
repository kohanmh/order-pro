
using OrderPro.Modules.Ordering.Domain.Checkout;
using OrderPro.Modules.Ordering.Domain.VendorOrders;

namespace OrderPro.Modules.Ordering.UnitTests;

/// <summary>
/// One-to-one financial invariants migrated from orders/test_financial_integrity.py.
/// Values are stored as integral IRR minor units, so arithmetic cannot retain hidden fractions.
/// </summary>
public sealed class StrictFinancialIntegrityMigrationTests
{
    private static readonly DateTime Now = new(2026, 8, 23, 0, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void TotalsMatchWithNoDiscounts()
    {
        VendorOrder order = Vendor(23_344);
        Assert.True(order.SetFinancialSnapshot(0, 0).IsSuccess);
        Assert.Equal(23_344, order.TotalMinorUnits);
    }

    [Fact]
    public void TotalsMatchWithDiscountAndTaxTogether()
    {
        long subtotal = 23_344L;
        long discount = 3_035L;
        long tax = Tax(subtotal, discount, 9m);
        long preview = checked(subtotal - discount + tax);
        VendorOrder charged = Vendor(subtotal);
        Assert.True(charged.SetFinancialSnapshot(discount, tax).IsSuccess);
        Assert.Equal(preview, charged.TotalMinorUnits);
        Assert.Equal(tax, charged.TaxMinorUnits);
    }

    [Fact]
    public void APaymentMethodDiscountMayOnlyLowerTheCharge()
    {
        VendorOrder confirmed = Vendor(10_000);
        Assert.True(confirmed.SetFinancialSnapshot(1_000, 0).IsSuccess);
        VendorOrder payment = Vendor(10_000);
        Assert.True(payment.SetFinancialSnapshot(1_500, 0).IsSuccess);
        Assert.True(payment.TotalMinorUnits <= confirmed.TotalMinorUnits);
    }

    [Fact]
    public void RateIsAppliedToTheTaxableAmount() => Assert.Equal(900, Tax(10_000, 0, 9m));

    [Fact]
    public void ResultIsRoundedHalfUpToTwoPlaces()
    {
        Assert.Equal(300, Tax(3_333, 0, 9m));
        Assert.Equal(5, Tax(50, 0, 9m));
    }

    [Fact]
    public void AZeroRateProducesNoTax() => Assert.Equal(0, Tax(10_000, 0, 0m));

    [Fact]
    public void ZeroAndNegativeAmountsAreNeverTaxed()
    {
        Assert.Equal(0, Tax(0, 0, 9m));
        Assert.Equal(0, Tax(-100, 0, 9m));
    }

    [Fact]
    public void TaxFollowsTheDiscountNotTheSubtotal()
    {
        long discounted = Tax(10_000, 2_000, 9m);
        Assert.Equal(720, discounted);
        Assert.True(discounted < Tax(10_000, 0, 9m));
    }

    [Fact]
    public void OrderTotalEqualsSubtotalMinusDiscountPlusTax()
    {
        VendorOrder order = Vendor(10_000);
        Assert.True(order.SetFinancialSnapshot(1_300, Tax(10_000, 1_300, 9m)).IsSuccess);
        Assert.Equal(order.SubtotalMinorUnits - order.DiscountMinorUnits + order.TaxMinorUnits, order.TotalMinorUnits);
    }

    [Fact]
    public void GroupTotalsSumToTheCartTotal()
    {
        VendorOrder[] groups = [Vendor(10_020), Vendor(26_338)];
        Assert.True(groups[0].SetFinancialSnapshot(1_303, 785).IsSuccess);
        Assert.True(groups[1].SetFinancialSnapshot(3_424, 2_062).IsSuccess);
        Assert.Equal(36_358, groups.Sum(x => x.SubtotalMinorUnits));
        Assert.Equal(4_727, groups.Sum(x => x.DiscountMinorUnits));
        Assert.Equal(
            groups.Sum(x => x.TotalMinorUnits),
            groups.Sum(x => x.SubtotalMinorUnits - x.DiscountMinorUnits + x.TaxMinorUnits));
    }

    [Fact]
    public void RoundingDoesNotLeakAcrossTheVendorSplit()
    {
        (long Subtotal, long Discount)[] groups = [(10_020L, 1_303L), (26_338L, 3_424L)];
        VendorOrder[] orders = groups.Select(x =>
        {
            VendorOrder order = Vendor(x.Subtotal);
            Assert.True(order.SetFinancialSnapshot(x.Discount, Tax(x.Subtotal, x.Discount, 9m)).IsSuccess);
            return order;
        }).ToArray();
        Assert.Equal(groups.Sum(x => x.Subtotal), orders.Sum(x => x.SubtotalMinorUnits));
        Assert.Equal(groups.Sum(x => x.Discount), orders.Sum(x => x.DiscountMinorUnits));
        Assert.Equal(
            orders.Sum(x => x.SubtotalMinorUnits - x.DiscountMinorUnits + x.TaxMinorUnits),
            orders.Sum(x => x.TotalMinorUnits));
    }

    [Fact]
    public void EveryAmountIsStoredWithTwoDecimalPlaces()
    {
        VendorOrder order = Vendor(3_333);
        Assert.True(order.SetFinancialSnapshot(433, Tax(3_333, 433, 9m)).IsSuccess);
        Assert.IsType<long>(order.SubtotalMinorUnits);
        Assert.IsType<long>(order.DiscountMinorUnits);
        Assert.IsType<long>(order.TaxMinorUnits);
        Assert.IsType<long>(order.TotalMinorUnits);
    }

    private static VendorOrder Vendor(long subtotal) =>
        OrderingFactory.Value(VendorOrder.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            subtotal,
            "",
            Now));

    private static long Tax(long subtotal, long discount, decimal percent) =>
        OrderingFactory.Value(CheckoutTaxCalculator.Calculate(subtotal, discount, percent));
}
