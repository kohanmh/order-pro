using OrderPro.Modules.Inventory.Domain.Distributor;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.Modules.Inventory.IntegrationEvents;
using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Domain.Stock;
using OrderPro.Modules.Inventory.Domain.Warehouses;

namespace OrderPro.Modules.Inventory.Application.Reservations.Commands.ReserveOrderStock;

internal sealed class ReserveOrderStockCommandHandler(
    IStockCommandRepository stocks,
    IWarehouseCommandRepository warehouses,
    IStockReservationCommandRepository reservations,
    IStockMovementCommandRepository movements,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork,
    ITransactionalEventPublisher<InventoryWriteModule> bus,
    IDistributorReservationCommandRepository distributorReservations) : ICommandHandler<ReserveOrderStockCommand>
{
    public async Task<Result> Handle(ReserveOrderStockCommand request, CancellationToken cancellationToken)
    {
        return await unitOfWork.ExecuteSerializableWithRecoveryAsync(async ct =>
        {
            if (await distributorReservations.ExistsForOrderAsync(request.OrderId, ct))
            {
                return Result.Success();
            }
            DateTime now = clock.UtcNow;
            DateTime expiresAt = now.AddHours(24);
            Stock? outcomeStock = null;

            foreach (ReserveOrderStockItem item in request.Items)
            {
                string key = $"place-order-reserve:{request.OrderId:N}:{item.OrderItemId:N}";
                StockReservation? existing = await reservations.GetByIdempotencyKeyAsync(key, ct);
                if (existing is not null)
                {
                    outcomeStock ??= await stocks.GetByIdAsync(existing.StockId, ct);
                    continue;
                }

                Result<Stock> resolved = await ResolveStockAsync(item, ct);
                if (resolved.IsFailure)
                {
                    return Result.Failure(resolved.Error);
                }

                Stock stock = resolved.Value;
                outcomeStock = stock;

                Result itemReserved = ReserveItem(
                    stock,
                    item,
                    key,
                    request.OrderId,
                    expiresAt,
                    now);

                if (itemReserved.IsFailure)
                {
                    return itemReserved;
                }
            }

            outcomeStock?.RecordReserved(request.OrderId);
            return Result.Success();
        }, async (error, ct) =>
        {
            Stock? stock = await FindOutcomeStockAsync(request, ct);
            if (stock is null)
            {
                await bus.PublishAsync(
                    new InventoryReservationFailedIntegrationEvent(
                        Guid.NewGuid(),
                        clock.UtcNow,
                        request.OrderId,
                        error.Description),
                    ct);
                return Result.Success();
            }

            stock.RecordReservationFailed(request.OrderId, error.Description);
            return Result.Success();
        },
        InventoryErrors.ConcurrencyConflict,
        InventoryErrors.IdempotencyConflict,
        cancellationToken);
    }

    private async Task<Stock?> FindOutcomeStockAsync(
        ReserveOrderStockCommand request,
        CancellationToken cancellationToken)
    {
        foreach (ReserveOrderStockItem item in request.Items)
        {
            Result<Stock> resolved = await ResolveStockAsync(item, cancellationToken);
            if (resolved.IsSuccess)
            {
                return resolved.Value;
            }
        }

        return null;
    }

    private async Task<Result<Stock>> ResolveStockAsync(ReserveOrderStockItem item, CancellationToken cancellationToken)
    {
        if (item.VendorBranchId is not Guid branchId || branchId == Guid.Empty)
        {
            return Result.Failure<Stock>(StockErrors.BranchRequired);
        }

        Warehouse? warehouse = await warehouses.GetActiveByVendorBranchAsync(branchId, cancellationToken);
        if (warehouse is null)
        {
            return Result.Failure<Stock>(StockErrors.InvalidWarehouse);
        }

        Stock? stock = await stocks.GetByProductWarehouseAsync(item.ProductId, warehouse.Id, cancellationToken);
        return stock is null || !stock.IsActive
            ? Result.Failure<Stock>(StockErrors.StockNotFound)
            : stock;
    }

    private Result ReserveItem(
        Stock stock,
        ReserveOrderStockItem item,
        string key,
        Guid orderId,
        DateTime expiresAt,
        DateTime now)
    {
        Result reserveStock = stock.Reserve(item.Quantity, now);
        if (reserveStock.IsFailure)
        {
            return reserveStock;
        }

        Result<StockReservation> reservation = StockReservation.Create(
            stock,
            item.OrderItemId,
            item.Quantity,
            key,
            expiresAt,
            now);

        if (reservation.IsFailure)
        {
            return Result.Failure(reservation.Error);
        }

        Result<StockMovement> movement = StockMovement.Reservation(
            stock,
            item.Quantity,
            "reservation:" + key,
            orderId,
            now);

        if (movement.IsFailure)
        {
            return Result.Failure(movement.Error);
        }

        reservations.Add(reservation.Value);
        movements.Add(movement.Value);
        return Result.Success();
    }
}
