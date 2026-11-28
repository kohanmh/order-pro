
using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.Domain.Checkout;

namespace OrderPro.Modules.Ordering.UnitTests;

/// <summary>
/// Proves Cart payable = Checkout payable = Invoice net for tax-inclusive settlement.
/// Invoice mirrors Finance InvoiceLine.NetMinorUnits (qty × exclusive unit − discount + tax)
/// which copies order line amounts at issuance — any 1-rial drift fails.
/// </summary>
public sealed class CartCheckoutInvoiceParityTests
{
    [Theory]
    [InlineData(8_000_000L, 7, 5, 5_000_000L)]
    [InlineData(1_170_000L, 1, 7, 0L)]
    [InlineData(8_000_000L, 7, 5, 0L)]
    [InlineData(11_000L, 2, 10, 2_000L)]
    [InlineData(900_000L, 1, 5, 60_000L)]
    public void Cart_checkout_invoice_payables_are_identical(
        long listedUnitInclusive,
        int quantity,
        int taxPercent,
        long exclusiveDiscount)
    {
        decimal tax = taxPercent;

        CartDisplayPrices cartLine = CartDisplayPricing.ComputeLine(
            listedUnitInclusive,
            quantity,
            tax,
            exclusiveDiscount);
        long cartPayable = (long)cartLine.FinalPrice;
        long cartSubtotal = (long)cartLine.BasePrice;
        long cartAfterDiscount = (long)cartLine.DiscountPrice;
        long cartDiscount = checked(cartSubtotal - cartAfterDiscount);
        long cartTax = checked(cartPayable - cartAfterDiscount);

        long unitNet = TaxInclusivePricing.NetMinorUnits(listedUnitInclusive, tax);
        long checkoutSubtotal = checked(unitNet * quantity);
        long checkoutDiscount = Math.Min(exclusiveDiscount, checkoutSubtotal);
        long checkoutTax = OrderingFactory.Value(
            CheckoutTaxCalculator.Calculate(checkoutSubtotal, checkoutDiscount, tax));
        long checkoutPayable = checked(checkoutSubtotal - checkoutDiscount + checkoutTax);

        // Finance InvoiceLine.NetMinorUnits = qty * exclusiveUnit - discount + tax (passthrough).
        long invoicePayable = checked(unitNet * quantity - checkoutDiscount + checkoutTax);

        Assert.True(
            cartPayable == checkoutPayable && checkoutPayable == invoicePayable,
            $"Parity broken by {Diff(cartPayable, checkoutPayable, invoicePayable)} rial(s). "
            + $"Cart={cartPayable}, Checkout={checkoutPayable}, Invoice={invoicePayable}. "
            + $"subtotal={checkoutSubtotal}, discount={checkoutDiscount}, tax={checkoutTax}.");

        Assert.Equal(checkoutSubtotal, cartSubtotal);
        Assert.Equal(checkoutDiscount, cartDiscount);
        Assert.Equal(checkoutTax, cartTax);
    }

    [Fact]
    public void Ceiling_case_reports_exact_checkout_payable()
    {
        CartDisplayPrices cart = CartDisplayPricing.ComputeLine(8_000_000m, 7, 5m, 5_000_000m);
        long checkout = SettlementPayable(8_000_000, 7, 5m, 5_000_000);

        Assert.Equal(50_750_003, checkout);
        Assert.Equal(checkout, (long)cart.FinalPrice);
    }

    private static long SettlementPayable(
        long listedUnitInclusive,
        int quantity,
        decimal taxPercent,
        long exclusiveDiscount)
    {
        long unitNet = TaxInclusivePricing.NetMinorUnits(listedUnitInclusive, taxPercent);
        long subtotal = checked(unitNet * quantity);
        long discount = Math.Min(exclusiveDiscount, subtotal);
        long tax = OrderingFactory.Value(CheckoutTaxCalculator.Calculate(subtotal, discount, taxPercent));
        return checked(subtotal - discount + tax);
    }

    private static long Diff(long cart, long checkout, long invoice)
    {
        long a = Math.Abs(cart - checkout);
        long b = Math.Abs(checkout - invoice);
        long c = Math.Abs(cart - invoice);
        return Math.Max(a, Math.Max(b, c));
    }
}
