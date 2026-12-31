using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Application.Stocks;
using OrderPro.Modules.Inventory.Domain.Lots;
using OrderPro.Modules.Inventory.Domain.Stock;

namespace OrderPro.Modules.Inventory.Application.Reservations;

internal static class ReservationTransition
{
    public static Task<Result<InventoryOperationResponse>> ExecuteAsync(
        IStockCommandRepository stocks,
        IInventoryLotCommandRepository lots,
        IStockReservationCommandRepository reservations,
        IStockReservationLotAllocationCommandRepository allocations,
        IStockMovementCommandRepository movements,
        IDateTimeProvider clock,
        IUnitOfWork unitOfWork,
        Guid reservationId,
        string idempotencyKey,
        Guid correlationId,
        string type,
        bool expired,
        CancellationToken cancellationToken) =>
        unitOfWork.ExecuteSerializableAsync(async ct =>
        {
            if (!IdempotencyKey.TryNormalizeOptional(idempotencyKey, out string canonical))
            {
                return Result.Failure<InventoryOperationResponse>(StockErrors.InvalidIdempotencyKey);
            }
            string key = type + ":" + canonical;
            StockReservation? reservation = await reservations.GetByIdAsync(reservationId, ct);
            if (reservation is null)
            {
                return Result.Failure<InventoryOperationResponse>(StockErrors.ReservationNotFound(reservationId));
            }

            StockMovement? prior = await movements.GetByIdempotencyKeyAsync(key, ct);
            if (prior is not null)
            {
                if (prior.StockId != reservation.StockId
                    || prior.Quantity != reservation.Quantity
                    || prior.CorrelationId != correlationId)
                {
                    return Result.Failure<InventoryOperationResponse>(InventoryErrors.IdempotencyConflict);
                }

                return new InventoryOperationResponse(reservationId, type, true);
            }

            Stock? stock = await stocks.GetByIdAsync(reservation.StockId, ct);
            if (stock is null)
            {
                return Result.Failure<InventoryOperationResponse>(StockErrors.NotFound(reservation.StockId));
            }

            IReadOnlyList<StockReservationLotAllocation> allocationRows =
                await allocations.GetByReservationAsync(reservationId, ct);
            if (allocationRows.Count > 0
                && allocationRows.Sum(x => x.Quantity) != reservation.Quantity)
            {
                return Result.Failure<InventoryOperationResponse>(StockErrors.ReservationLotAllocationIncomplete);
            }

            DateTime now = clock.UtcNow;
            Result transition = type == "commit" ? stock.Commit(reservation.Quantity, now) : stock.Release(reservation.Quantity, now);
            if (transition.IsFailure)
            {
                return Result.Failure<InventoryOperationResponse>(transition.Error);
            }

            Result reservationState = type == "commit" ? reservation.Commit() : reservation.Release(expired);
            if (reservationState.IsFailure)
            {
                return Result.Failure<InventoryOperationResponse>(reservationState.Error);
            }

            foreach (StockReservationLotAllocation allocation in allocationRows)
            {
                InventoryLot? lot = await lots.GetByIdAsync(allocation.LotId, ct);
                if (lot is null)
                {
                    return Result.Failure<InventoryOperationResponse>(InventoryLotErrors.NotFound(allocation.LotId));
                }

                Result lotResult = type == "commit"
                    ? lot.Commit(allocation.Quantity, now)
                    : lot.Release(allocation.Quantity, now);
                if (lotResult.IsFailure)
                {
                    return Result.Failure<InventoryOperationResponse>(lotResult.Error);
                }

                Result allocationResult = type == "commit" ? allocation.Commit() : allocation.Release(expired);
                if (allocationResult.IsFailure)
                {
                    return Result.Failure<InventoryOperationResponse>(allocationResult.Error);
                }
            }

            Result<StockMovement> movement = StockMovement.Create(
                stock,
                reservation.Quantity,
                "reservation_" + type,
                key,
                correlationId,
                now);

            if (movement.IsFailure)
            {
                return Result.Failure<InventoryOperationResponse>(movement.Error);
            }

            movements.Add(movement.Value);
            return new InventoryOperationResponse(reservationId, type, false);
        },
        InventoryErrors.ConcurrencyConflict,
        InventoryErrors.IdempotencyConflict,
        cancellationToken);
}
