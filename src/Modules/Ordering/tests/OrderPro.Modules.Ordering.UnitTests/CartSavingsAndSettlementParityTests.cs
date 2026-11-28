using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.Domain.RouteSettlements;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.UnitTests;

public sealed class CartSavingsAndSettlementParityTests
{
    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(2_000, 10_000, 20)]
    [InlineData(4_000, 30_000, 13)]
    [InlineData(0, 30_000, 0)]
    public void SavingsPercentageUsesActualMoneyAndSafeWholeNumberRounding(long saved, long gross, int expected)
    {
        Assert.Equal(expected, CartSavings.Percent(saved, gross));
    }

    [Fact]
    public void LineSavingsStackMarkdownAndEveryApplicableScheme()
    {
        var capped = new CartSavingsLine(10_000, 10_000, 3, [4_000]);
        var markdownAndScheme = new CartSavingsLine(10_000, 8_000, 1, [1_000, 500]);
        var untouched = new CartSavingsLine(5_000, 5_000, 1, [0]);

        Assert.Equal(13, capped.SavingsPercent);
        Assert.Equal(3_500, markdownAndScheme.SavingsMinorUnits);
        Assert.Equal(35, markdownAndScheme.SavingsPercent);
        Assert.Equal(0, untouched.SavingsPercent);
    }

    [Fact]
    public void CartSummaryUsesSameGrossAndSavingsAsItsLines()
    {
        (long GrossMinorUnits, long SavingsMinorUnits, int SavingsPercent) result = CartSavings.Summarize(
        [
            new CartSavingsLine(5_000, 5_000, 2, [2_000]),
            new CartSavingsLine(5_000, 5_000, 1, [0]),
            new CartSavingsLine(20_000, 20_000, 2, [0])
        ]);

        Assert.Equal(55_000, result.GrossMinorUnits);
        Assert.Equal(2_000, result.SavingsMinorUnits);
        Assert.Equal(4, result.SavingsPercent);
    }

    [Fact]
    public void SettlementFourWaySplitIsConservativeAndDefaultsRemainderToSellable()
    {
        RouteSettlementSplit split = OrderingFactory.Value(RouteSettlementSplit.Create(10, 3, 2, 1, 1));
        Result<RouteSettlementSplit> overAccounted = RouteSettlementSplit.Create(5, 3, 1, 1, 1);

        Assert.Equal(10, split.Accounted);
        Assert.Equal(5, split.SellableReturn);
        Assert.True(overAccounted.IsFailure);
        Assert.Equal(SettlementErrors.ExceedsLoaded.Code, overAccounted.Error.Code);
    }
}
