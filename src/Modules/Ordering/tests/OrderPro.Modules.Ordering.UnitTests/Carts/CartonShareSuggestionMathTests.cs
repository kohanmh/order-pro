using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartDiscountSuggestions;

namespace OrderPro.Modules.Ordering.UnitTests.Carts;

public sealed class CartonShareSuggestionMathTests
{
    [Fact]
    public void Four_of_twelve_plus_ten_of_fifteen_is_exactly_one_carton()
    {
        (Int128 num, Int128 den) = CartonShareSuggestionMath.Sum(
        [
            (4, 12),
            (10, 15)
        ]);
        Assert.Equal(0, CartonShareSuggestionMath.Compare(num, den, 1.00m));
        Assert.Equal(1.00m, CartonShareSuggestionMath.ToDisplayDecimal(num, den));
    }

    [Fact]
    public void Four_of_twelve_plus_nine_of_fifteen_misses_one_carton()
    {
        (Int128 num, Int128 den) = CartonShareSuggestionMath.Sum(
        [
            (4, 12),
            (9, 15)
        ]);
        Assert.True(CartonShareSuggestionMath.Compare(num, den, 1.00m) < 0);
    }

    [Fact]
    public void Pieces_to_reach_accounts_for_other_products_exact_share()
    {
        (Int128 otherNum, Int128 otherDen) =
            CartonShareSuggestionMath.Sum([(4, 12)]);
        int? needed = CartonShareSuggestionMath.PiecesToReachMinimum(
            otherNum,
            otherDen,
            1.00m,
            15);
        Assert.Equal(10, needed);
    }

    [Fact]
    public void Display_rounding_does_not_change_engine_compare()
    {
        (Int128 num, Int128 den) = CartonShareSuggestionMath.Sum(
        [
            (1, 3)
        ]);
        Assert.Equal(0.33m, CartonShareSuggestionMath.ToDisplayDecimal(num, den, 2));
        Assert.True(CartonShareSuggestionMath.Compare(num, den, 0.33m) >= 0);
        Assert.True(CartonShareSuggestionMath.Compare(num, den, 0.34m) < 0);
    }
}
