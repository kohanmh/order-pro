using OrderPro.Modules.Ordering.Domain.Orders;
using OrderPro.Modules.Ordering.Domain.Orders.OrderVolumeGiftDecisions;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Abstractions.Inventory;
using OrderPro.Modules.Ordering.Application.Orders.Commands.CancelOrder;

namespace OrderPro.Modules.Ordering.UnitTests;

public sealed class CancelOrderCommandHandlerTests
{
    private static readonly DateTime PricedAt = new(2026, 8, 18, 10, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task AlreadyCancelled_does_not_save()
    {
        Order order = PendingOrder();
        Assert.True(order.Transition(OrderStatus.Cancelled).IsSuccess);
        var orders = new FakeOrderRepository(order);
        var unitOfWork = new FakeUnitOfWork();
        var handler = new CancelOrderCommandHandler(orders, unitOfWork, new FakeClock(), new DisabledStockReservationCoordinator());

        Result result = await handler.Handle(
            new CancelOrderCommand(order.Id, "retry"),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(0, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task ApprovedOrder_is_left_in_place()
    {
        Order order = PendingOrder();
        Assert.True(order.Transition(OrderStatus.Approved).IsSuccess);
        var handler = new CancelOrderCommandHandler(
            new FakeOrderRepository(order),
            new FakeUnitOfWork(),
            new FakeClock(),
            new DisabledStockReservationCoordinator());

        Result result = await handler.Handle(
            new CancelOrderCommand(order.Id, "Invoice issuance failed. Inventory was released."),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(OrderStatus.Approved, order.Status);
    }

    [Fact]
    public async Task PendingOrder_is_cancelled()
    {
        Order order = PendingOrder();
        var unitOfWork = new FakeUnitOfWork();
        var handler = new CancelOrderCommandHandler(
            new FakeOrderRepository(order),
            unitOfWork,
            new FakeClock(),
            new DisabledStockReservationCoordinator());

        Result result = await handler.Handle(
            new CancelOrderCommand(order.Id, "Inventory reservation failed"),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(OrderStatus.Cancelled, order.Status);
        Assert.Equal(1, unitOfWork.SaveCount);
        Assert.Contains(order.StatusHistory, history => history.ToStatus == OrderStatus.Cancelled);
    }

    private static Order PendingOrder()
    {
        DateTime now = new(2026, 8, 18, 12, 0, 0, DateTimeKind.Utc);
        Order order = OrderingFactory.Value(Order.Create(Guid.NewGuid(), Guid.NewGuid(), now));
        Assert.True(order.AddLine(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            1,
            10_000,
            "IRR",
            PricedAt,
            PricedAt.AddHours(-1),
            PricedAt.AddHours(1)).IsSuccess);
        Assert.True(order.Submit().IsSuccess);
        return order;
    }

    private sealed class FakeClock : IDateTimeProvider
    {
        public DateTime UtcNow { get; } = new(2026, 8, 18, 12, 30, 0, DateTimeKind.Utc);
        public DateTime Now => UtcNow;
    }

    private sealed class FakeUnitOfWork : IUnitOfWork
    {
        public void ReleaseCommittedTracking() { }

        public int SaveCount { get; private set; }

        public Task SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveCount++;
            return Task.CompletedTask;
        }

        public Task<Result> SaveAsync(
            Error concurrencyError,
            Error conflictError,
            CancellationToken cancellationToken = default)
        {
            SaveCount++;
            return Task.FromResult(Result.Success());
        }

        public Task<Result<T>> ExecuteSerializableAsync<T>(
            Func<CancellationToken, Task<Result<T>>> action,
            Error concurrencyError,
            Error conflictError,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<Result> ExecuteSerializableAsync(
            Func<CancellationToken, Task<Result>> action,
            Error concurrencyError,
            Error conflictError,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class FakeOrderRepository(Order order) : IOrderCommandRepository
    {
        public Task<Order?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(id == order.Id ? order : null);

        public Task<Order?> GetOwnedAsync(Guid userId, Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult<Order?>(null);

        public Task<IReadOnlyList<Order>> ListOwnedAsync(
            Guid userId,
            Guid? customerId,
            Guid? storeId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Order>>([]);

        public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(id == order.Id);

        public void Add(Order order) => throw new NotSupportedException();

        public void InsertVolumeGiftDecision(OrderVolumeGiftDecision decision) => throw new NotSupportedException();

        public void Delete(Order order) => throw new NotSupportedException();
        public Task<bool> ExistsAsync(System.Linq.Expressions.Expression<Func<Order, bool>> predicate, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<bool> OrderLineExistsAsync(Guid orderLineId, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<bool> MatchesOrderPriceAsync(Guid orderLineId, Guid productId, long unitPriceMinorUnits, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<Guid?> FindDiscountReservationAsync(Guid orderId, CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    private sealed class DisabledStockReservationCoordinator : IOrderStockReservationCoordinator
    {
        public bool IsDistributorAtomicReservationEnabled => false;
        public Task<Result> ReserveAsync(Order order, IReadOnlyList<OrderPro.Modules.Ordering.Domain.VendorOrders.VendorOrder> vendorOrders, CancellationToken cancellationToken) => Task.FromResult(Result.Success());
        public Task<Result> CancelBeforeDispatchAsync(Guid orderId, Guid? vendorOrderId, string reasonCode, string idempotencyKey, CancellationToken cancellationToken) => Task.FromResult(Result.Success());
        public Task<Result> MarkReadyToSendAsync(Guid orderId, CancellationToken cancellationToken) => Task.FromResult(Result.Success());
        public Task<bool> HasDistributorReservationAsync(Guid orderId, CancellationToken cancellationToken) => Task.FromResult(false);
    }
}
