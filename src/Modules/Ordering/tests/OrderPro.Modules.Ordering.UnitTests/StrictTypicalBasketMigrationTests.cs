
using OrderPro.Modules.Ordering.Domain.Checkout;

namespace OrderPro.Modules.Ordering.UnitTests;

public sealed class StrictTypicalBasketMigrationTests
{
    private static readonly Guid Product = Guid.NewGuid();

    [Fact]
    public void QuantityIsMedianNotPeriodTotal() =>
        Assert.Equal(12, Assert.Single(Basket([Line(12, 1), Line(12, 2), Line(12, 3), Line(12, 4)])).Quantity);

    [Fact]
    public void OneBulkWeekDoesNotRaiseUsualQuantity() =>
        Assert.Equal(12, Assert.Single(Basket([Line(12, 1), Line(12, 2), Line(12, 3), Line(96, 4)])).Quantity);

    [Fact]
    public void OccasionalProductsAreExcluded()
    {
        var rare = Guid.NewGuid();
        IReadOnlyList<TypicalBasketLine> rows = Basket(
            [Line(12, 1), Line(12, 2), Line(12, 3), Line(12, 4), Line(2, 4, rare)]);
        Assert.DoesNotContain(rows, x => x.ProductId == rare);
    }

    [Fact]
    public void HabitThresholdIsConfigurable()
    {
        IReadOnlyList<TypicalBasketLine> rows = Basket(
            [Line(1, 1), Line(1, 2, Guid.NewGuid()), Line(1, 3, Guid.NewGuid()), Line(1, 4, Guid.NewGuid())],
            0.25m);
        Assert.Contains(rows, x => x.ProductId == Product);
    }

    [Fact]
    public void MostHabitualProductsComeFirst()
    {
        var less = Guid.NewGuid();
        IReadOnlyList<TypicalBasketLine> rows = Basket(
            [Line(1, 1), Line(1, 2), Line(1, 3), Line(1, 4), Line(6, 1, less), Line(6, 2, less)]);
        Assert.Equal(Product, rows[0].ProductId);
    }

    [Fact]
    public void NoOrdersYieldEmptyBasket() => Assert.Empty(Basket([]));

    [Fact]
    public void EachRowReportsSeenInAndOccasionCount()
    {
        TypicalBasketLine row = Assert.Single(Basket([Line(6, 1), Line(6, 2), Line(6, 3), Line(1, 4, Guid.NewGuid())]));
        Assert.Equal(3, row.SeenIn);
        Assert.Equal(4, row.OccasionCount);
    }

    [Fact]
    public void QuantitiesRemainWholeIntegers()
    {
        TypicalBasketLine row = Assert.Single(Basket([Line(11, 1), Line(12, 2)]));
        Assert.Equal(12, row.Quantity);
    }

    [Fact]
    public void VendorSplitOrdersOnSameDayCountAsOneTrip()
    {
        IReadOnlyList<TypicalBasketLine> rows = Basket([Line(100, 21), Line(100, 22)]);
        TypicalBasketLine row = Assert.Single(rows);
        Assert.Equal(2, row.SeenIn);
        Assert.Equal(2, row.OccasionCount);
    }

    [Fact]
    public void SameProductFromTwoVendorsInOneTripIsCombined()
    {
        TypicalBasketLine row = Assert.Single(Basket([Line(6, 21), Line(6, 21)]));
        Assert.Equal(12, row.Quantity);
        Assert.Equal(1, row.OccasionCount);
    }

    [Fact]
    public void OrdersWithoutTimestampRemainSeparateOccasions()
    {
        TypicalBasketLine row = Assert.Single(Basket([new HistoricalOrderLine(Product, 5, null), new HistoricalOrderLine(Product, 7, null)]));
        Assert.Equal(2, row.SeenIn);
        Assert.Equal(2, row.OccasionCount);
    }

    private static HistoricalOrderLine Line(int quantity, int day, Guid? product = null) =>
        new(product ?? Product, quantity, new DateOnly(2026, 7, day));

    private static IReadOnlyList<TypicalBasketLine> Basket(
        IEnumerable<HistoricalOrderLine> lines,
        decimal minOrderShare = 0.5m) =>
        OrderingFactory.Value(TypicalBasketCalculator.Calculate(lines, minOrderShare));
}
