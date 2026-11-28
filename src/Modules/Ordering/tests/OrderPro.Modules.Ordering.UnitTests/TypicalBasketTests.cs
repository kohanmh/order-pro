
using OrderPro.Modules.Ordering.Domain.Checkout;

namespace OrderPro.Modules.Ordering.UnitTests;

public sealed class TypicalBasketTests
{
    [Fact]
    public void UsesShoppingDaysFrequencyAndMedianInsteadOfMonthlySum()
    {
        var usual = Guid.NewGuid();
        var rare = Guid.NewGuid();
        var day1 = new DateOnly(2026, 8, 1);
        var day2 = new DateOnly(2026, 8, 8);
        var day3 = new DateOnly(2026, 8, 15);
        var day4 = new DateOnly(2026, 8, 22);

        IReadOnlyList<TypicalBasketLine> result = OrderingFactory.Value(TypicalBasketCalculator.Calculate(
        [
            new HistoricalOrderLine(usual, 4, day1),
            new HistoricalOrderLine(usual, 2, day1),
            new HistoricalOrderLine(usual, 6, day2),
            new HistoricalOrderLine(usual, 60, day3),
            new HistoricalOrderLine(rare, 2, day4)
        ]));

        TypicalBasketLine line = Assert.Single(result);
        Assert.Equal(usual, line.ProductId);
        Assert.Equal(6, line.Quantity);
        Assert.Equal(3, line.SeenIn);
        Assert.Equal(4, line.OccasionCount);
    }

    [Fact]
    public void EvenMedianUsesDeterministicBankersRounding()
    {
        var product = Guid.NewGuid();
        IReadOnlyList<TypicalBasketLine> result = OrderingFactory.Value(TypicalBasketCalculator.Calculate(
        [
            new HistoricalOrderLine(product, 2, new DateOnly(2026, 8, 1)),
            new HistoricalOrderLine(product, 3, new DateOnly(2026, 8, 2))
        ]));

        Assert.Equal(2, Assert.Single(result).Quantity);
    }
}
