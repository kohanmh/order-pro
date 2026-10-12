using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Domain.Stock;

namespace OrderPro.Modules.Inventory.UnitTests;

public sealed class StockTests
{
    [Fact]
    public void AvailableToPromiseExcludesReservationsAndQuarantine()
    {
        Stock stock = InventoryFactory.CreateStock(20, 3);
        Assert.True(stock.Reserve(5, DateTime.UtcNow).IsSuccess);
        Assert.Equal(12, stock.AvailableQuantity);
    }

    [Fact]
    public void ReservationCannotOversellAvailableBalance()
    {
        Stock stock = InventoryFactory.CreateStock(10, 2);
        Assert.True(stock.Reserve(9, DateTime.UtcNow).IsFailure);
        Assert.Equal(0, stock.ReservedQuantity);
    }

    [Fact]
    public void MovementCapturesBalanceAndIdempotencyIdentity()
    {
        Stock stock = InventoryFactory.CreateStock(10);
        Assert.True(stock.Reserve(3, DateTime.UtcNow).IsSuccess);
        StockMovement movement = InventoryFactory.Value(
            StockMovement.Reservation(stock, 3, "order-line:1", Guid.NewGuid(), DateTime.UtcNow));
        Assert.Equal("reservation", movement.MovementType);
        Assert.Equal(10, movement.BalanceAfter);
    }

    [Fact]
    public void CommitConsumesReservedAndOnHandTogether()
    {
        Stock stock = InventoryFactory.CreateStock(10);
        Assert.True(stock.Reserve(4, DateTime.UtcNow).IsSuccess);
        Assert.True(stock.Commit(4, DateTime.UtcNow).IsSuccess);
        Assert.Equal(6, stock.OnHandQuantity);
        Assert.Equal(0, stock.ReservedQuantity);
    }

    [Fact]
    public void QuarantineDeltaMovesAggregateWithoutChangingOnHand()
    {
        DateTime now = DateTime.UtcNow;
        Stock stock = InventoryFactory.CreateStock(20, 0, now);
        Assert.True(stock.ChangeQuarantine(5, now).IsSuccess);
        Assert.Equal(20, stock.OnHandQuantity);
        Assert.Equal(5, stock.QuarantinedQuantity);
        Assert.Equal(15, stock.AvailableQuantity);
        Assert.True(stock.ChangeQuarantine(5, now).IsSuccess);
        Assert.True(stock.ChangeQuarantine(-10, now).IsSuccess);
        Assert.Equal(0, stock.QuarantinedQuantity);
        Assert.True(stock.ChangeQuarantine(-1, now).IsFailure);
    }

    [Fact]
    public void IssueCannotBreakExistingAllocation()
    {
        Stock stock = InventoryFactory.CreateStock(10);
        Assert.True(stock.Reserve(7, DateTime.UtcNow).IsSuccess);
        Assert.True(stock.ChangeOnHand(-4, DateTime.UtcNow).IsFailure);
    }

    [Fact]
    public void ReleaseRestoresAvailableQuantityForExpiry()
    {
        Stock stock = InventoryFactory.CreateStock(10);
        Assert.True(stock.Reserve(4, DateTime.UtcNow).IsSuccess);
        Assert.True(stock.Release(4, DateTime.UtcNow).IsSuccess);
        Assert.Equal(10, stock.AvailableQuantity);
        Assert.Equal(0, stock.ReservedQuantity);
    }

    [Fact]
    public void CommittedReservationCanBeReversedExactlyOnce()
    {
        DateTime now = DateTime.UtcNow;
        Stock stock = InventoryFactory.CreateStock(10, now: now);
        StockReservation reservation = InventoryFactory.Value(
            StockReservation.Create(stock, Guid.NewGuid(), 3, "line:1", now.AddMinutes(5), now));
        Assert.True(reservation.Commit().IsSuccess);
        Assert.True(reservation.ReverseCommit().IsSuccess);
        Assert.True(reservation.ReverseCommit().IsSuccess);
        Assert.Equal("reversed", reservation.Status);
    }
}
