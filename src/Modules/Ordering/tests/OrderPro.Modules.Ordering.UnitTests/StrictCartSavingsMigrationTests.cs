
using OrderPro.Modules.Ordering.Domain.Carts;

namespace OrderPro.Modules.Ordering.UnitTests;

/// <summary>One-to-one executable mappings for every displayed cart-savings calculation.</summary>
public sealed class StrictCartSavingsMigrationTests
{
    [Fact]
    public void AnEmptyLineDoesNotDivideByZero() => Assert.Equal(0, CartSavings.Percent(0, 0));

    [Fact]
    public void AWholePercentageIsExact() => Assert.Equal(20, CartSavings.Percent(2_000, 10_000));

    [Fact]
    public void AFractionIsRoundedToAWholeNumber() => Assert.Equal(13, CartSavings.Percent(4_000, 30_000));

    [Fact]
    public void NothingTakenOffReadsAsZero() => Assert.Equal(0, CartSavings.Percent(0, 30_000));

    [Fact]
    public void ACappedSchemeShowsWhatWasReallyTakenOff()
    {
        var line = new CartSavingsLine(10_000, 10_000, 3, [4_000]);
        Assert.Equal(4_000, line.SavingsMinorUnits);
        Assert.Equal(13, line.SavingsPercent);
    }

    [Fact]
    public void AFixedAmountSchemeStillGetsAPercentage() =>
        Assert.Equal(50, new CartSavingsLine(10_000, 10_000, 1, [5_000]).SavingsPercent);

    [Fact]
    public void OnlyTheLinesASchemeTouchesCarryAPercentage()
    {
        var touched = new CartSavingsLine(5_000, 5_000, 2, [2_000]);
        var untouched = new CartSavingsLine(5_000, 5_000, 1, [0]);
        Assert.Equal(20, touched.SavingsPercent);
        Assert.Equal(0, untouched.SavingsPercent);
    }

    [Fact]
    public void AMarkdownAlreadyInThePriceCountsToo() =>
        Assert.Equal(20, new CartSavingsLine(10_000, 8_000, 1, []).SavingsPercent);

    [Fact]
    public void AMarkdownAndASchemeAreAddedTogether()
    {
        var line = new CartSavingsLine(10_000, 8_000, 1, [1_000]);
        Assert.Equal(3_000, line.SavingsMinorUnits);
        Assert.Equal(30, line.SavingsPercent);
    }

    [Fact]
    public void SeveralSchemesOnOneLineStack() =>
        Assert.Equal(15, new CartSavingsLine(10_000, 10_000, 1, [1_000, 500]).SavingsPercent);

    [Fact]
    public void TheGroupPercentageIsMeasuredAgainstTheListTotal()
    {
        (long GrossMinorUnits, long SavingsMinorUnits, int SavingsPercent) result = CartSavings.Summarize(
        [
            new CartSavingsLine(5_000, 5_000, 2, [2_000]),
            new CartSavingsLine(5_000, 5_000, 1, [0])
        ]);
        Assert.Equal(2_000, result.SavingsMinorUnits);
        Assert.Equal(15_000, result.GrossMinorUnits);
        Assert.Equal(13, result.SavingsPercent);
    }

    [Fact]
    public void TheCartWideGrossAddsEveryGroupUp()
    {
        (long GrossMinorUnits, long SavingsMinorUnits, int SavingsPercent) result = CartSavings.Summarize(
        [
            new CartSavingsLine(10_000, 10_000, 1, [1_000]),
            new CartSavingsLine(20_000, 20_000, 2, [])
        ]);
        Assert.Equal(50_000, result.GrossMinorUnits);
        Assert.Equal(2, result.SavingsPercent);
    }

    [Fact]
    public void ACartWithNoDiscountShowsNoPercentage()
    {
        var line = new CartSavingsLine(10_000, 10_000, 1, []);
        (long GrossMinorUnits, long SavingsMinorUnits, int SavingsPercent) result = CartSavings.Summarize([line]);
        Assert.Equal(0, line.SavingsPercent);
        Assert.Equal(0, result.SavingsPercent);
    }
}
