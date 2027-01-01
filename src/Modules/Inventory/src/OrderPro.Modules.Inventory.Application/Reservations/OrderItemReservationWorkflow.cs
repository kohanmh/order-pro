using OrderPro.Modules.Inventory.Domain.Distributor;
using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Domain.Lots;
using OrderPro.Modules.Inventory.Domain.Stock;

namespace OrderPro.Modules.Inventory.Application.Reservations;

internal static class OrderItemReservationWorkflow
{
    public static Task<Result<int>> TransitionAsync(
        IStockCommandRepository stocks,
        IInventoryLotCommandRepository lots,
        IStockReservationCommandRepository reservations,
        IStockReservationLotAllocationCommandRepository allocations,
        IDateTimeProvider clock,
        IUnitOfWork unitOfWork,
        Guid orderItemId,
        bool commit,
        CancellationToken cancellationToken,
        IDistributorReservationCommandRepository? distributorReservations = null) =>
        unitOfWork.ExecuteSerializableAsync(async ct =>
        {
            if (distributorReservations is not null
                && await distributorReservations.ExistsForOrderLineAsync(orderItemId, ct))
            {
                return Result.Failure<int>(StockErrors.DistributorManagedStock);
            }

            DateTime now = clock.UtcNow;
            IReadOnlyList<StockReservation> rows = await reservations.GetActiveByOrderItemAsync(orderItemId, ct);
            foreach (StockReservation reservation in rows)
            {
                Stock? stock = await stocks.GetByIdAsync(reservation.StockId, ct);
                if (stock is null)
                {
                    return Result.Failure<int>(StockErrors.NotFound(reservation.StockId));
                }

                Result stockResult = commit
                    ? stock.Commit(reservation.Quantity, now)
                    : stock.Release(reservation.Quantity, now);
                if (stockResult.IsFailure)
                {
                    return Result.Failure<int>(stockResult.Error);
                }

                Result reservationResult = commit ? reservation.Commit() : reservation.Release();
                if (reservationResult.IsFailure)
                {
                    return Result.Failure<int>(reservationResult.Error);
                }

                Result lotsResult = await TransitionLotsAsync(lots, allocations, reservation, false, commit, now, ct);
                if (lotsResult.IsFailure)
                {
                    return Result.Failure<int>(lotsResult.Error);
                }
            }

            return rows.Count;
        },
        InventoryErrors.ConcurrencyConflict,
        InventoryErrors.IdempotencyConflict,
        cancellationToken);

    public static Task<Result> ReverseAsync(
        IStockCommandRepository stocks,
        IInventoryLotCommandRepository lots,
        IStockReservationCommandRepository reservations,
        IStockReservationLotAllocationCommandRepository allocations,
        IStockMovementCommandRepository movements,
        IDateTimeProvider clock,
        IUnitOfWork unitOfWork,
        Guid orderItemId,
        CancellationToken cancellationToken,
        IDistributorReservationCommandRepository? distributorReservations = null) =>
        unitOfWork.ExecuteSerializableAsync(async ct =>
        {
            if (distributorReservations is not null
                && await distributorReservations.ExistsForOrderLineAsync(orderItemId, ct))
            {
                return Result.Failure(StockErrors.DistributorManagedStock);
            }

            DateTime now = clock.UtcNow;
            IReadOnlyList<StockReservation> rows = await reservations.GetCommittedByOrderItemAsync(orderItemId, ct);
            foreach (StockReservation reservation in rows)
            {
                Stock? stock = await stocks.GetByIdAsync(reservation.StockId, ct);
                if (stock is null)
                {
                    return Result.Failure(StockErrors.NotFound(reservation.StockId));
                }

                Result restore = stock.ChangeOnHand(reservation.Quantity, now);
                if (restore.IsFailure)
                {
                    return restore;
                }

                Result reverse = reservation.ReverseCommit();
                if (reverse.IsFailure)
                {
                    return reverse;
                }

                IReadOnlyList<StockReservationLotAllocation> allocationRows =
                    await allocations.GetByReservationAsync(reservation.Id, ct);
                if (allocationRows.Count > 0
                    && allocationRows.Sum(x => x.Quantity) != reservation.Quantity)
                {
                    return Result.Failure(StockErrors.ReservationLotAllocationIncomplete);
                }

                foreach (StockReservationLotAllocation allocation in allocationRows)
                {
                    InventoryLot? lot = await lots.GetByIdAsync(allocation.LotId, ct);
                    if (lot is null)
                    {
                        return Result.Failure(InventoryLotErrors.NotFound(allocation.LotId));
                    }

                    Result lotResult = lot.ReverseCommit(allocation.Quantity, now);
                    if (lotResult.IsFailure)
                    {
                        return lotResult;
                    }

                    Result allocationResult = allocation.Reverse();
                    if (allocationResult.IsFailure)
                    {
                        return allocationResult;
                    }
                }

                Result<StockMovement> movement = StockMovement.Create(
                    stock,
                    reservation.Quantity,
                    "commit_reversal",
                    $"reverse:{reservation.Id:N}",
                    orderItemId,
                    now);

                if (movement.IsFailure)
                {
                    return Result.Failure(movement.Error);
                }

                movements.Add(movement.Value);
            }

            return Result.Success();
        },
        InventoryErrors.ConcurrencyConflict,
        InventoryErrors.IdempotencyConflict,
        cancellationToken);

    private static async Task<Result> TransitionLotsAsync(
        IInventoryLotCommandRepository lots,
        IStockReservationLotAllocationCommandRepository allocations,
        StockReservation reservation,
        bool expired,
        bool commit,
        DateTime now,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<StockReservationLotAllocation> allocationRows =
            await allocations.GetByReservationAsync(reservation.Id, cancellationToken);
        if (allocationRows.Count == 0)
        {
            return Result.Success();
        }

        if (allocationRows.Sum(x => x.Quantity) != reservation.Quantity)
        {
            return Result.Failure(StockErrors.ReservationLotAllocationIncomplete);
        }

        foreach (StockReservationLotAllocation allocation in allocationRows)
        {
            InventoryLot? lot = await lots.GetByIdAsync(allocation.LotId, cancellationToken);
            if (lot is null)
            {
                return Result.Failure(InventoryLotErrors.NotFound(allocation.LotId));
            }

            Result lotResult = commit
                ? lot.Commit(allocation.Quantity, now)
                : lot.Release(allocation.Quantity, now);
            if (lotResult.IsFailure)
            {
                return lotResult;
            }

            Result allocationResult = commit ? allocation.Commit() : allocation.Release(expired);
            if (allocationResult.IsFailure)
            {
                return allocationResult;
            }
        }

        return Result.Success();
    }
}
