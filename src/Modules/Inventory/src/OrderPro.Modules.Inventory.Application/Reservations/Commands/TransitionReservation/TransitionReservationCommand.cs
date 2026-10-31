using FluentValidation;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Application.Stocks;
using OrderPro.Modules.Inventory.Domain;
using OrderPro.Modules.Inventory.Domain.Lots;
using OrderPro.Modules.Inventory.Domain.Stock;

namespace OrderPro.Modules.Inventory.Application.Reservations.Commands.TransitionReservation;

public sealed record CommitReservationCommand(
    Guid ReservationId,
    string IdempotencyKey,
    Guid CorrelationId) : ICommand<InventoryOperationResponse>;

public sealed record ReleaseReservationCommand(
    Guid ReservationId,
    string IdempotencyKey,
    Guid CorrelationId) : ICommand<InventoryOperationResponse>;

public sealed record ExpireReservationCommand(
    Guid ReservationId,
    string IdempotencyKey,
    Guid CorrelationId) : ICommand<InventoryOperationResponse>;

internal sealed class CommitReservationCommandValidator : AbstractValidator<CommitReservationCommand>
{
    public CommitReservationCommandValidator()
    {
        RuleFor(x => x.ReservationId).NotEmpty();
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160);
        RuleFor(x => x.CorrelationId).NotEmpty();
    }
}

internal sealed class ReleaseReservationCommandValidator : AbstractValidator<ReleaseReservationCommand>
{
    public ReleaseReservationCommandValidator()
    {
        RuleFor(x => x.ReservationId).NotEmpty();
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160);
        RuleFor(x => x.CorrelationId).NotEmpty();
    }
}

internal sealed class ExpireReservationCommandValidator : AbstractValidator<ExpireReservationCommand>
{
    public ExpireReservationCommandValidator()
    {
        RuleFor(x => x.ReservationId).NotEmpty();
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160);
        RuleFor(x => x.CorrelationId).NotEmpty();
    }
}

internal sealed class CommitReservationCommandHandler(
    IStockRepository stocks,
    IInventoryLotRepository lots,
    IStockReservationRepository reservations,
    IStockReservationLotAllocationRepository allocations,
    IStockMovementRepository movements,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork)
    : ICommandHandler<CommitReservationCommand, InventoryOperationResponse>
{
    public Task<Result<InventoryOperationResponse>> Handle(
        CommitReservationCommand request,
        CancellationToken cancellationToken) =>
        ReservationTransition.ExecuteAsync(
            stocks, lots, reservations, allocations, movements, clock, unitOfWork,
            request.ReservationId, request.IdempotencyKey, request.CorrelationId, "commit", false, cancellationToken);
}

internal sealed class ReleaseReservationCommandHandler(
    IStockRepository stocks,
    IInventoryLotRepository lots,
    IStockReservationRepository reservations,
    IStockReservationLotAllocationRepository allocations,
    IStockMovementRepository movements,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork)
    : ICommandHandler<ReleaseReservationCommand, InventoryOperationResponse>
{
    public Task<Result<InventoryOperationResponse>> Handle(
        ReleaseReservationCommand request,
        CancellationToken cancellationToken) =>
        ReservationTransition.ExecuteAsync(
            stocks, lots, reservations, allocations, movements, clock, unitOfWork,
            request.ReservationId, request.IdempotencyKey, request.CorrelationId, "release", false, cancellationToken);
}

internal sealed class ExpireReservationCommandHandler(
    IStockRepository stocks,
    IInventoryLotRepository lots,
    IStockReservationRepository reservations,
    IStockReservationLotAllocationRepository allocations,
    IStockMovementRepository movements,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork)
    : ICommandHandler<ExpireReservationCommand, InventoryOperationResponse>
{
    public Task<Result<InventoryOperationResponse>> Handle(
        ExpireReservationCommand request,
        CancellationToken cancellationToken) =>
        ReservationTransition.ExecuteAsync(
            stocks, lots, reservations, allocations, movements, clock, unitOfWork,
            request.ReservationId, request.IdempotencyKey, request.CorrelationId, "expire", true, cancellationToken);
}

internal static class ReservationTransition
{
    public static Task<Result<InventoryOperationResponse>> ExecuteAsync(
        IStockRepository stocks,
        IInventoryLotRepository lots,
        IStockReservationRepository reservations,
        IStockReservationLotAllocationRepository allocations,
        IStockMovementRepository movements,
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
            string key = type + ":" + idempotencyKey.Trim();
            StockReservation? reservation = await reservations.GetAsync(reservationId, ct);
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

            Stock? stock = await stocks.GetAsync(reservation.StockId, ct);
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
                InventoryLot? lot = await lots.GetAsync(allocation.LotId, ct);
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

            movements.Insert(movement.Value);
            return new InventoryOperationResponse(reservationId, type, false);
        },
        InventoryErrors.ConcurrencyConflict,
        InventoryErrors.IdempotencyConflict,
        cancellationToken);
}
