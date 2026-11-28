
using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Domain.PromotionReservations;
using OrderPro.Modules.Engagement.Domain.Promotions;
namespace OrderPro.Modules.Engagement.UnitTests.Promotions;

public sealed class PromotionTests
{
    [Fact]
    public void Quote_respects_window_and_minimum_amount()
    {
        DateTime start = new(2026, 10, 1, 8, 0, 0, DateTimeKind.Utc);
        DateTime end = start.AddHours(2);
        Promotion promotion = Promotion.Create("save10", PromotionValueKind.Percent, 10m, 10_000m, 0, 0m, start, end).Value;

        Assert.Equal(0m, promotion.Quote(9_999m, start.AddMinutes(1)));
        Assert.Equal(1_000m, promotion.Quote(10_000m, start.AddMinutes(1)));
        Assert.Equal(0m, promotion.Quote(10_000m, end));
    }

    [Fact]
    public void Reserve_commit_and_release_update_quota_and_budget()
    {
        DateTime start = new(2026, 10, 1, 8, 0, 0, DateTimeKind.Utc);
        Promotion promotion = Promotion.Create("save10", PromotionValueKind.Percent, 10m, 0m, 1, 1_000m, start, start.AddDays(1)).Value;

        Assert.True(promotion.Reserve(100m).IsSuccess);
        Assert.Equal(1, promotion.ReservedUses);
        Assert.Equal(100m, promotion.ReservedBudget);
        Assert.True(promotion.Commit(100m).IsSuccess);
        Assert.Equal(0, promotion.ReservedUses);
        Assert.Equal(1, promotion.CommittedUses);
        Assert.Equal(100m, promotion.CommittedBudget);
        Assert.True(promotion.Reserve(100m).IsFailure);

        Promotion second = Promotion.Create("save20", PromotionValueKind.Percent, 20m, 0m, 0, 1_000m, start, start.AddDays(1)).Value;
        Assert.True(second.Reserve(100m).IsSuccess);
        Assert.True(second.Release(100m).IsSuccess);
        Assert.Equal(0, second.ReservedUses);
        Assert.Equal(0m, second.ReservedBudget);
    }

    [Fact]
    public void Reservation_is_idempotent_for_commit_and_release_transitions()
    {
        DateTime now = new(2026, 10, 1, 8, 0, 0, DateTimeKind.Utc);
        PromotionReservation reservation = PromotionReservation.Create(Guid.NewGuid(), "key-1", "fingerprint-1", 250m, now).Value;

        Assert.True(reservation.Commit(now.AddMinutes(1)).IsSuccess);
        Assert.True(reservation.Commit(now.AddMinutes(2)).IsSuccess);
        Assert.True(reservation.Release(now.AddMinutes(3)).IsFailure);
    }
}
