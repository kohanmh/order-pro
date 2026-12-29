using OrderPro.BuildingBlocks.Domain;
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

    [Fact]
    public void Released_reservation_can_be_reactivated_with_the_same_fingerprint()
    {
        var orderId = Guid.NewGuid();
        DateTime now = new(2026, 12, 29, 8, 0, 0, DateTimeKind.Utc);
        DiscountReservation reservation = DiscountReservation.Create(
            orderId, Guid.NewGuid(), "reserve-key", "fingerprint", "{}",
            100_000, 4_000, 96_000, now.AddMinutes(15), now).Value;

        Assert.True(reservation.Transition(false, "release-key", now.AddMinutes(1)).Value);
        Assert.True(reservation.Reactivate(
            "fingerprint",
            "{}",
            100_000,
            4_000,
            96_000,
            now.AddMinutes(30),
            now.AddMinutes(2)).IsSuccess);
        Assert.Equal(DiscountReservationState.Reserved, reservation.State);
        Assert.Null(reservation.TransitionIdempotencyKey);
        Assert.True(reservation.Transition(true, "commit-key", now.AddMinutes(3)).Value);
    }

    [Fact]
    public void Reactivate_rejects_a_different_fingerprint()
    {
        DateTime now = new(2026, 12, 29, 8, 0, 0, DateTimeKind.Utc);
        DiscountReservation reservation = DiscountReservation.Create(
            Guid.NewGuid(), Guid.NewGuid(), "reserve-key", "fingerprint", "{}",
            100_000, 4_000, 96_000, now.AddMinutes(15), now).Value;
        Assert.True(reservation.Transition(false, "release-key", now).Value);

        Result reactivate = reservation.Reactivate(
            "other-fingerprint",
            "{}",
            100_000,
            4_000,
            96_000,
            now.AddMinutes(30),
            now.AddMinutes(1));
        Assert.True(reactivate.IsFailure);
        Assert.Equal(DiscountReservationErrors.IdempotencyConflict, reactivate.Error);
        Assert.Equal(DiscountReservationState.Released, reservation.State);
    }
}
