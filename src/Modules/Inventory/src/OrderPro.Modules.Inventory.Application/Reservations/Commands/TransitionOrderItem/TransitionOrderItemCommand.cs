using FluentValidation;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Domain;
using OrderPro.Modules.Inventory.Domain.Lots;
using OrderPro.Modules.Inventory.Domain.Stock;

namespace OrderPro.Modules.Inventory.Application.Reservations.Commands.TransitionOrderItem;

public sealed record CommitOrderItemReservationsCommand(Guid OrderItemId) : ICommand<int>;
public sealed record ReleaseOrderItemReservationsCommand(Guid OrderItemId) : ICommand<int>;
public sealed record ReverseCommittedOrderItemCommand(Guid OrderItemId) : ICommand;

internal sealed class CommitOrderItemReservationsCommandValidator : AbstractValidator<CommitOrderItemReservationsCommand>
{
    public CommitOrderItemReservationsCommandValidator() => RuleFor(x => x.OrderItemId).NotEmpty();
}

internal sealed class ReleaseOrderItemReservationsCommandValidator : AbstractValidator<ReleaseOrderItemReservationsCommand>
{
    public ReleaseOrderItemReservationsCommandValidator() => RuleFor(x => x.OrderItemId).NotEmpty();
}

internal sealed class ReverseCommittedOrderItemCommandValidator : AbstractValidator<ReverseCommittedOrderItemCommand>
{
    public ReverseCommittedOrderItemCommandValidator() => RuleFor(x => x.OrderItemId).NotEmpty();
}

internal sealed class CommitOrderItemReservationsCommandHandler(
    IStockRepository stocks,
    IInventoryLotRepository lots,
    IStockReservationRepository reservations,
    IStockReservationLotAllocationRepository allocations,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork)
    : ICommandHandler<CommitOrderItemReservationsCommand, int>
{
    public Task<Result<int>> Handle(CommitOrderItemReservationsCommand request, CancellationToken cancellationToken) =>
        OrderItemReservationWorkflow.TransitionAsync(
            stocks, lots, reservations, allocations, clock, unitOfWork, request.OrderItemId, true, cancellationToken);
}

internal sealed class ReleaseOrderItemReservationsCommandHandler(
    IStockRepository stocks,
    IInventoryLotRepository lots,
    IStockReservationRepository reservations,
    IStockReservationLotAllocationRepository allocations,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork)
    : ICommandHandler<ReleaseOrderItemReservationsCommand, int>
{
    public Task<Result<int>> Handle(ReleaseOrderItemReservationsCommand request, CancellationToken cancellationToken) =>
        OrderItemReservationWorkflow.TransitionAsync(
            stocks, lots, reservations, allocations, clock, unitOfWork, request.OrderItemId, false, cancellationToken);
}

internal sealed class ReverseCommittedOrderItemCommandHandler(
    IStockRepository stocks,
    IInventoryLotRepository lots,
    IStockReservationRepository reservations,
    IStockReservationLotAllocationRepository allocations,
    IStockMovementRepository movements,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork)
    : ICommandHandler<ReverseCommittedOrderItemCommand>
{
    public Task<Result> Handle(ReverseCommittedOrderItemCommand request, CancellationToken cancellationToken) =>
        OrderItemReservationWorkflow.ReverseAsync(
            stocks, lots, reservations, allocations, movements, clock, unitOfWork, request.OrderItemId, cancellationToken);
}

internal static class OrderItemReservationWorkflow
{
    public static Task<Result<int>> TransitionAsync(
        IStockRepository stocks,
        IInventoryLotRepository lots,
        IStockReservationRepository reservations,
        IStockReservationLotAllocationRepository allocations,
        IDateTimeProvider clock,
        IUnitOfWork unitOfWork,
        Guid orderItemId,
        bool commit,
        CancellationToken cancellationToken) =>
        unitOfWork.ExecuteSerializableAsync(async ct =>
        {
            DateTime now = clock.UtcNow;
            IReadOnlyList<StockReservation> rows = await reservations.GetActiveByOrderItemAsync(orderItemId, ct);
            foreach (StockReservation reservation in rows)
            {
                Stock? stock = await stocks.GetAsync(reservation.StockId, ct);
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
        IStockRepository stocks,
        IInventoryLotRepository lots,
        IStockReservationRepository reservations,
        IStockReservationLotAllocationRepository allocations,
        IStockMovementRepository movements,
        IDateTimeProvider clock,
        IUnitOfWork unitOfWork,
        Guid orderItemId,
        CancellationToken cancellationToken) =>
        unitOfWork.ExecuteSerializableAsync(async ct =>
        {
            DateTime now = clock.UtcNow;
            IReadOnlyList<StockReservation> rows = await reservations.GetCommittedByOrderItemAsync(orderItemId, ct);
            foreach (StockReservation reservation in rows)
            {
                Stock? stock = await stocks.GetAsync(reservation.StockId, ct);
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
                    InventoryLot? lot = await lots.GetAsync(allocation.LotId, ct);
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

                movements.Insert(movement.Value);
            }

            return Result.Success();
        },
        InventoryErrors.ConcurrencyConflict,
        InventoryErrors.IdempotencyConflict,
        cancellationToken);

    private static async Task<Result> TransitionLotsAsync(
        IInventoryLotRepository lots,
        IStockReservationLotAllocationRepository allocations,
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
            InventoryLot? lot = await lots.GetAsync(allocation.LotId, cancellationToken);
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
