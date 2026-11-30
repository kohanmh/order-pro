using OrderPro.Modules.Engagement.Domain.DiscountReservations;
using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.UnitTests.Discounts;

public sealed class DiscountReservationCommitTests
{
    [Fact]
    public void Retrying_commit_with_order_key_does_not_commit_twice()
    {
        var orderId = Guid.NewGuid();
        DateTime now = new(2026, 11, 30, 8, 0, 0, DateTimeKind.Utc);
        DiscountReservation reservation = DiscountReservation.Create(
            orderId, Guid.NewGuid(), "reserve-key", "fingerprint", "{}",
            100_000, 4_000, 96_000, now.AddMinutes(15), now).Value;
        string commitKey = $"order:{orderId:N}:discount-commit";

        Assert.True(reservation.Transition(true, commitKey, now).Value);
        Assert.False(reservation.Transition(true, commitKey, now.AddMinutes(1)).Value);
        Assert.Equal(DiscountReservationState.Committed, reservation.State);
        Assert.True(reservation.Transition(false, "release-key", now.AddMinutes(2)).IsFailure);
    }
}
