using OrderPro.Modules.Inventory.Domain.Distributor;
using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Domain.Lots;
using OrderPro.Modules.Inventory.Domain.Stock;

namespace OrderPro.Modules.Inventory.Application.Maintenance.Commands.ExpireReservationsMaintenance;

internal sealed class ExpireReservationsMaintenanceCommandHandler(
    IStockCommandRepository stocks,
    IInventoryLotCommandRepository lots,
    IStockReservationCommandRepository reservations,
    IStockReservationLotAllocationCommandRepository allocations,
    IStockMovementCommandRepository movements,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork,
    IDistributorReservationCommandRepository distributorReservations) : ICommandHandler<ExpireReservationsMaintenanceCommand, MaintenanceCountResponse>
{
    public async Task<Result<MaintenanceCountResponse>> Handle(
        ExpireReservationsMaintenanceCommand request,
        CancellationToken cancellationToken)
    {
        DateTime now = clock.UtcNow;
        int limit = Math.Clamp(request.Limit ?? 500, 1, 5000);
        IReadOnlyList<StockReservation> rows = await reservations.GetExpiredActiveAsync(now, limit, cancellationToken);
        if (!request.Apply)
        {
            return new MaintenanceCountResponse(rows.Count, false);
        }

        return await unitOfWork.ExecuteSerializableAsync(async ct =>
        {
            IReadOnlyList<StockReservation> toExpire =
                await reservations.GetExpiredActiveAsync(now, limit, ct);
            foreach (StockReservation reservation in toExpire)
            {
                if (await distributorReservations.ExistsForOrderLineAsync(reservation.OrderItemId, ct))
                {
                    continue;
                }

                Stock? stock = await stocks.GetByIdAsync(reservation.StockId, ct);
                if (stock is null)
                {
                    return Result.Failure<MaintenanceCountResponse>(StockErrors.NotFound(reservation.StockId));
                }

                Result release = stock.Release(reservation.Quantity, now);
                if (release.IsFailure)
                {
                    return Result.Failure<MaintenanceCountResponse>(release.Error);
                }

                Result expired = reservation.Release(true);
                if (expired.IsFailure)
                {
                    return Result.Failure<MaintenanceCountResponse>(expired.Error);
                }

                IReadOnlyList<StockReservationLotAllocation> allocationRows =
                    await allocations.GetByReservationAsync(reservation.Id, ct);
                if (allocationRows.Count > 0
                    && allocationRows.Sum(x => x.Quantity) != reservation.Quantity)
                {
                    return Result.Failure<MaintenanceCountResponse>(StockErrors.ReservationLotAllocationIncomplete);
                }

                foreach (StockReservationLotAllocation allocation in allocationRows)
                {
                    InventoryLot? lot = await lots.GetByIdAsync(allocation.LotId, ct);
                    if (lot is null)
                    {
                        return Result.Failure<MaintenanceCountResponse>(InventoryLotErrors.NotFound(allocation.LotId));
                    }

                    Result lotRelease = lot.Release(allocation.Quantity, now);
                    if (lotRelease.IsFailure)
                    {
                        return Result.Failure<MaintenanceCountResponse>(lotRelease.Error);
                    }

                    Result allocationRelease = allocation.Release(true);
                    if (allocationRelease.IsFailure)
                    {
                        return Result.Failure<MaintenanceCountResponse>(allocationRelease.Error);
                    }
                }

                Result<StockMovement> movement = StockMovement.Create(
                    stock,
                    reservation.Quantity,
                    "reservation_expire",
                    $"expire:{reservation.Id:N}",
                    reservation.OrderItemId,
                    now);

                if (movement.IsFailure)
                {
                    return Result.Failure<MaintenanceCountResponse>(movement.Error);
                }

                movements.Add(movement.Value);
            }

            return new MaintenanceCountResponse(toExpire.Count, true);
        },
        InventoryErrors.ConcurrencyConflict,
        InventoryErrors.IdempotencyConflict,
        cancellationToken);
    }
}
