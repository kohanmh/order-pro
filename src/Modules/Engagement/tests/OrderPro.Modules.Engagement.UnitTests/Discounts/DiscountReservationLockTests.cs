using OrderPro.Modules.Engagement.Application.Discounts.Shared;

namespace OrderPro.Modules.Engagement.UnitTests.Discounts;

public sealed class DiscountReservationLockTests
{
    [Fact]
    public void Resources_are_stable_regardless_of_input_order()
    {
        var orderId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var first = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var second = Guid.Parse("22222222-2222-2222-2222-222222222222");
        var third = Guid.Parse("33333333-3333-3333-3333-333333333333");

        IReadOnlyList<string> left = DiscountReservationLock.Resources(orderId, [third, first, second, first]);
        IReadOnlyList<string> right = DiscountReservationLock.Resources(orderId, [second, third, first]);

        Assert.Equal(left, right);
        Assert.Equal(DiscountReservationLock.Reservation(orderId), left[0]);
        Assert.Equal(
            [DiscountReservationLock.Discount(first), DiscountReservationLock.Discount(second), DiscountReservationLock.Discount(third)],
            left.Skip(1).ToArray());
    }

    [Fact]
    public void Independent_orders_do_not_share_reservation_or_discount_keys()
    {
        var orderA = Guid.NewGuid();
        var orderB = Guid.NewGuid();
        var discountA = Guid.NewGuid();
        var discountB = Guid.NewGuid();

        IReadOnlyList<string> left = DiscountReservationLock.Resources(orderA, [discountA]);
        IReadOnlyList<string> right = DiscountReservationLock.Resources(orderB, [discountB]);

        Assert.Empty(left.Intersect(right));
    }

    [Theory]
    [InlineData(0, "GrantedImmediately")]
    [InlineData(1, "GrantedAfterWait")]
    [InlineData(-1, "Timeout")]
    [InlineData(-2, "Cancelled")]
    [InlineData(-3, "DeadlockVictim")]
    [InlineData(-999, "ParameterOrExecutionError")]
    public void Lock_result_codes_are_interpreted(int code, string outcome) =>
        Assert.Equal(outcome, DiscountReservationLock.Interpret(code));
}
