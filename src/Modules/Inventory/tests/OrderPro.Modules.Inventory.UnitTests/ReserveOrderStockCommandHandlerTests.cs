using OrderPro.Modules.Inventory.Domain.Distributor;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Application.Reservations.Commands.ReserveOrderStock;
using OrderPro.Modules.Inventory.Domain.Stock;
using OrderPro.Modules.Inventory.Domain.Warehouses;
using OrderPro.Modules.Inventory.IntegrationEvents;

namespace OrderPro.Modules.Inventory.UnitTests;

public sealed class ReserveOrderStockCommandHandlerTests
{
    [Fact]
    public async Task PlaceOrder_reserves_warehouse_stock_without_lots()
    {
        DateTime now = new(2026, 10, 31, 12, 0, 0, DateTimeKind.Utc);
        var branchId = Guid.NewGuid();
        Warehouse warehouse = InventoryFactory.Value(Warehouse.Create("Main", "MAIN", branchId));
        warehouse.SetDistributorManaged(true);
        var productId = Guid.NewGuid();
        Stock stock = InventoryFactory.CreateStock(productId, warehouse.Id, 50, 0, now);
        var bus = new FakeEventBus();
        var handler = new ReserveOrderStockCommandHandler(
            new FakeStockRepository(stock),
            new FakeWarehouseRepository(warehouse),
            new FakeReservationRepository(),
            new FakeMovementRepository(),
            new FakeClock(now),
            new FakeUnitOfWork(),
            bus,
            new FakeDistributorReservationLookup());

        var orderId = Guid.NewGuid();
        Result result = await handler.Handle(
            new ReserveOrderStockCommand(
                orderId,
                [new ReserveOrderStockItem(productId, 3, Guid.NewGuid(), warehouse.VendorBranchId)]),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(3, stock.ReservedQuantity);
        Assert.Equal(47, stock.AvailableQuantity);
        Assert.Contains(
            stock.DomainEvents(),
            domainEvent => domainEvent is OrderPro.Modules.Inventory.Domain.Stock.Events.InventoryReservedDomainEvent reserved
                && reserved.OrderId == orderId);
        Assert.Empty(bus.Published);
    }

    [Fact]
    public async Task PlaceOrder_fails_on_warehouse_quantity_not_lot_stock()
    {
        DateTime now = new(2026, 10, 31, 12, 0, 0, DateTimeKind.Utc);
        var branchId = Guid.NewGuid();
        Warehouse warehouse = InventoryFactory.Value(Warehouse.Create("Main", "MAIN", branchId));
        warehouse.SetDistributorManaged(true);
        var productId = Guid.NewGuid();
        Stock stock = InventoryFactory.CreateStock(productId, warehouse.Id, 2, 0, now);
        var handler = new ReserveOrderStockCommandHandler(
            new FakeStockRepository(stock),
            new FakeWarehouseRepository(warehouse),
            new FakeReservationRepository(),
            new FakeMovementRepository(),
            new FakeClock(now),
            new FakeUnitOfWork(),
            new FakeEventBus(),
            new FakeDistributorReservationLookup());

        Result result = await handler.Handle(
            new ReserveOrderStockCommand(
                Guid.NewGuid(),
                [new ReserveOrderStockItem(productId, 5, Guid.NewGuid(), warehouse.VendorBranchId)]),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(
            StockErrors.InsufficientAvailable.Description,
            stock.DomainEvents()
                .OfType<OrderPro.Modules.Inventory.Domain.Stock.Events.InventoryReservationFailedDomainEvent>()
                .Single()
                .Reason);
    }

    private sealed class FakeDistributorReservationLookup : IDistributorReservationCommandRepository
    {
        public Task<DistributorOrderReservation?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<bool> ExistsAsync(System.Linq.Expressions.Expression<Func<DistributorOrderReservation, bool>> predicate, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public void Add(DistributorOrderReservation entity) => throw new NotSupportedException();
        public void Delete(DistributorOrderReservation entity) => throw new NotSupportedException();
        public Task<bool> ExistsForOrderAsync(Guid orderId, CancellationToken cancellationToken) =>
            Task.FromResult(false);

        public Task<bool> ExistsForOrderLineAsync(Guid orderLineId, CancellationToken cancellationToken) =>
            Task.FromResult(false);
    }

    private sealed class FakeClock(DateTime utcNow) : IDateTimeProvider
    {
        public DateTime UtcNow { get; } = utcNow;
        public DateTime Now => UtcNow;
    }

    private sealed class FakeEventBus : ITransactionalEventPublisher<InventoryWriteModule>
    {
        public List<object> Published { get; } = [];
        public Task PublishAsync<T>(T integrationEvent, EventDeliveryOptions options, CancellationToken cancellationToken = default)
            where T : IIntegrationEvent => PublishAsync(integrationEvent, cancellationToken);

        public Task PublishAsync<T>(T integrationEvent, CancellationToken cancellationToken = default)
            where T : IIntegrationEvent
        {
            Published.Add(integrationEvent);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeUnitOfWork : IUnitOfWork
    {
        public async Task<Result> ExecuteSerializableWithRecoveryAsync(Func<CancellationToken, Task<Result>> action,
            Func<Error, CancellationToken, Task<Result>> recover, Error concurrencyError, Error conflictError,
            CancellationToken cancellationToken = default)
        {
            Result result = await action(cancellationToken);
            return result.IsFailure && result.Error.Type is ErrorType.Problem or ErrorType.NotFound
                ? await recover(result.Error, cancellationToken) : result;
        }
        public Task SaveChangesAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<Result> SaveAsync(
            Error concurrencyError,
            Error conflictError,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success());

        public async Task<Result<T>> ExecuteSerializableAsync<T>(
            Func<CancellationToken, Task<Result<T>>> action,
            Error concurrencyError,
            Error conflictError,
            CancellationToken cancellationToken = default) =>
            await action(cancellationToken);

        public async Task<Result> ExecuteSerializableAsync(
            Func<CancellationToken, Task<Result>> action,
            Error concurrencyError,
            Error conflictError,
            CancellationToken cancellationToken = default) =>
            await action(cancellationToken);
    }

    private sealed class FakeStockRepository(Stock stock) : IStockCommandRepository
    {
        public Task<bool> ExistsAsync(System.Linq.Expressions.Expression<Func<Stock, bool>> predicate, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public void Delete(Stock entity) => throw new NotSupportedException();

        public Task<Stock?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(id == stock.Id ? stock : null);

        public Task<Stock?> GetByProductWarehouseAsync(
            Guid productId,
            Guid warehouseId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(
                productId == stock.ProductId && warehouseId == stock.WarehouseId ? stock : null);

        public void Add(Stock stock) => throw new NotSupportedException();

        public void SetOriginalRowVersion(Stock stock, byte[] rowVersion)
        {
        }
    }

    private sealed class FakeWarehouseRepository(Warehouse warehouse) : IWarehouseCommandRepository
    {
        public Task<bool> ExistsAsync(System.Linq.Expressions.Expression<Func<Warehouse, bool>> predicate, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<Warehouse?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(id == warehouse.Id ? warehouse : null);

        public Task<Warehouse?> GetFirstActiveAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<Warehouse?>(warehouse);

        public Task<Warehouse?> GetActiveByVendorBranchAsync(
            Guid vendorBranchId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<Warehouse?>(warehouse);

        public Task<bool> IsActiveAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);

        public Task<bool> IsCodeTakenAsync(
            string code,
            Guid? excludeId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(false);

        public Task<bool> HasOccupancyAsync(Guid warehouseId, CancellationToken cancellationToken = default) =>
            Task.FromResult(false);

        public void Add(Warehouse warehouse) => throw new NotSupportedException();

        public void Delete(Warehouse warehouse) => throw new NotSupportedException();
    }

    private sealed class FakeReservationRepository : IStockReservationCommandRepository
    {
        public Task<bool> ExistsAsync(System.Linq.Expressions.Expression<Func<StockReservation, bool>> predicate, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public void Delete(StockReservation entity) => throw new NotSupportedException();

        private readonly List<StockReservation> _rows = [];

        public Task<StockReservation?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(_rows.FirstOrDefault(x => x.Id == id));

        public Task<StockReservation?> GetByIdempotencyKeyAsync(
            string key,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(_rows.FirstOrDefault(x => x.IdempotencyKey == key));

        public Task<IReadOnlyList<StockReservation>> GetActiveByOrderItemAsync(
            Guid orderItemId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<StockReservation>>(
                [.. _rows.Where(x => x.OrderItemId == orderItemId && x.Status == "active")]);

        public Task<IReadOnlyList<StockReservation>> GetCommittedByOrderItemAsync(
            Guid orderItemId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<StockReservation>>([]);

        public Task<IReadOnlyList<StockReservation>> GetExpiredActiveAsync(
            DateTime utcNow,
            int limit,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<StockReservation>>([]);

        public void Add(StockReservation reservation) => _rows.Add(reservation);
    }

    private sealed class FakeMovementRepository : IStockMovementCommandRepository
    {
        public Task<bool> ExistsAsync(System.Linq.Expressions.Expression<Func<StockMovement, bool>> predicate, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public void Delete(StockMovement entity) => throw new NotSupportedException();
        public Task<StockMovement?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult<StockMovement?>(null);

        public Task<StockMovement?> GetByIdempotencyKeyAsync(
            string key,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<StockMovement?>(null);

        public void Add(StockMovement movement)
        {
        }
    }
}
