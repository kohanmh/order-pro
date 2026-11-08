using OrderPro.Modules.Inventory.Domain.Stock;

namespace OrderPro.Modules.Inventory.UnitTests;

public sealed class PaymentFailureReservationRecoveryTests
{
    [Fact]
    public void Failed_payment_releases_active_reservation_and_is_idempotent()
    {
        DateTime now = new(2026, 11, 8, 8, 0, 0, DateTimeKind.Utc);
        Stock stock = InventoryFactory.CreateStock(10, now: now);
        Assert.True(stock.Reserve(3, now).IsSuccess);
        StockReservation reservation = InventoryFactory.Value(
            StockReservation.Create(
                stock,
                Guid.NewGuid(),
                3,
                "payment-failure:reservation-1",
                now.AddMinutes(10),
                now));

        Assert.True(reservation.Release().IsSuccess);
        Assert.Equal("released", reservation.Status);
        Assert.True(reservation.Release().IsSuccess);
        Assert.True(reservation.Commit().IsFailure);
        Assert.True(stock.Release(3, now).IsSuccess);
        Assert.Equal(10, stock.AvailableQuantity);
        Assert.Equal(0, stock.ReservedQuantity);
    }

    [Fact]
    public void Expired_reservation_cannot_be_committed_after_recovery()
    {
        DateTime now = new(2026, 11, 8, 8, 0, 0, DateTimeKind.Utc);
        Stock stock = InventoryFactory.CreateStock(5, now: now);
        StockReservation reservation = InventoryFactory.Value(
            StockReservation.Create(
                stock,
                Guid.NewGuid(),
                2,
                "payment-failure:reservation-2",
                now.AddMinutes(1),
                now));

        Assert.True(reservation.Release(expired: true).IsSuccess);
        Assert.Equal("expired", reservation.Status);
        Assert.True(reservation.Commit().IsFailure);
    }
}
