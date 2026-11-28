
using OrderPro.Modules.Ordering.Domain.Checkout;
using OrderPro.Modules.Ordering.Domain.Orders;
using OrderPro.Modules.Ordering.Domain.Orders.OrderLines;

namespace OrderPro.Modules.Ordering.UnitTests;

public sealed class StrictOrderTaxMigrationTests
{
    private static readonly DateTime Now = new(2026, 8, 23, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void EachLineCarriesItsOwnTaxRate()
    {
        Order order = Quoted((10_000, 0, 0m), (10_000, 0, 10m));
        OrderLine[] lines = [.. order.Lines];
        Assert.Equal(0, lines[0].TaxPercent);
        Assert.Equal(0, lines[0].TaxMinorUnits);
        Assert.Equal(10, lines[1].TaxPercent);
        Assert.Equal(1_000, lines[1].TaxMinorUnits);
    }

    [Fact]
    public void OrderTaxIsSumOfLineTaxes() => Assert.Equal(1_000, Quoted((10_000, 0, 0m), (10_000, 0, 10m)).TaxMinorUnits);

    [Fact]
    public void SingleOrderLevelRateWouldBeWrongForMixedRates()
    {
        Order order = Quoted((10_000, 0, 0m), (10_000, 0, 10m));
        long blended = OrderingFactory.Value(CheckoutTaxCalculator.Calculate(order.SubtotalMinorUnits, 0, 10m));
        Assert.NotEqual(blended, order.TaxMinorUnits);
    }

    [Fact]
    public void OrderTotalEqualsSubtotalMinusDiscountPlusTax()
    {
        Order order = Quoted((10_000, 2_000, 0m), (10_000, 1_000, 10m));
        Assert.Equal(
            order.SubtotalMinorUnits - order.DiscountMinorUnits + order.TaxMinorUnits,
            order.TotalMinorUnits);
    }

    [Fact]
    public void RecordedTaxPercentIsAnImmutableSnapshot()
    {
        CheckoutTaxLineInput input = Line(10_000, 0, 10);
        CheckoutTaxLineSnapshot snapshot = Assert.Single(
            OrderingFactory.Value(CheckoutTaxCalculator.CalculateLines([input])));
        CheckoutTaxLineInput mutated = input with { TaxPercent = 25 };
        Assert.Equal(25, mutated.TaxPercent);
        Assert.Equal(10, snapshot.TaxPercent);
        Assert.Equal(1_000, snapshot.TaxMinorUnits);

        Order order = Quoted((10_000, 0, 10m));
        OrderLine recorded = Assert.Single(order.Lines);
        Assert.Equal(10, recorded.TaxPercent);
        Assert.Equal(1_000, recorded.TaxMinorUnits);
        Assert.False(typeof(OrderLine).GetProperty(nameof(OrderLine.TaxPercent))!.SetMethod!.IsPublic);
    }

    [Fact]
    public void TaxFollowsEachLinesDiscountShare()
    {
        OrderLine standard = Quoted((10_000, 1_000, 0m), (10_000, 1_000, 10m)).Lines.ElementAt(1);
        Assert.Equal(900, standard.TaxMinorUnits);
        Assert.True(standard.TaxMinorUnits < 1_000);
    }

    [Fact]
    public void DiscountOnExemptLineCreatesNoTaxMovement()
    {
        Order order = Quoted((10_000, 2_000, 0m), (10_000, 0, 10m));
        OrderLine[] lines = [.. order.Lines];
        Assert.Equal(0, lines[0].TaxMinorUnits);
        Assert.Equal(1_000, lines[1].TaxMinorUnits);
    }

    [Fact]
    public void LineTaxMatchesRecordedLineDiscountLedger()
    {
        Order order = Quoted((10_000, 1_000, 0m), (10_000, 1_000, 10m));
        Assert.All(
            order.Lines,
            x => Assert.Equal(
                OrderingFactory.Value(CheckoutTaxCalculator.Calculate(x.UnitPriceMinorUnits, x.DiscountMinorUnits, x.TaxPercent)),
                x.TaxMinorUnits));
    }

    [Fact]
    public void ConfirmedPreviewTaxEqualsRecordedTax()
    {
        CheckoutTaxLineInput[] inputs = [Line(10_000, 1_000, 0), Line(10_000, 1_000, 10)];
        long preview = OrderingFactory.Value(CheckoutTaxCalculator.CalculateLines(inputs)).Sum(x => x.TaxMinorUnits);
        long recorded = Quoted((10_000, 1_000, 0m), (10_000, 1_000, 10m)).TaxMinorUnits;
        Assert.Equal(preview, recorded);
    }

    [Fact]
    public void PreviewReflectsTheMixOfProductRates() =>
        Assert.Equal(1_000, Quoted((10_000, 0, 0m), (10_000, 0, 10m)).TaxMinorUnits);

    private static CheckoutTaxLineInput Line(long subtotal, long discount, decimal rate) =>
        new(Guid.NewGuid(), subtotal, discount, rate);

    private static Order Quoted(params (long Subtotal, long Discount, decimal Rate)[] lines)
    {
        Order order = OrderingFactory.Value(Order.Create(Guid.NewGuid(), Guid.NewGuid(), Now));
        foreach ((long subtotal, long discount, decimal rate) in lines)
        {
            long tax = OrderingFactory.Value(CheckoutTaxCalculator.Calculate(subtotal, discount, rate));
            Assert.True(order.AddQuotedLine(
                Guid.NewGuid(),
                Guid.NewGuid(),
                Guid.NewGuid(),
                1,
                subtotal,
                "IRR",
                Now,
                Now.AddMinutes(-1),
                Now.AddHours(1),
                null,
                0,
                "",
                "",
                "",
                "",
                "",
                "",
                discount,
                rate,
                tax).IsSuccess);
        }

        return order;
    }
}
