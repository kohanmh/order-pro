using FluentValidation;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Application.Abstractions.Identity;
using OrderPro.Modules.Inventory.Application.Abstractions.Ordering;
using OrderPro.Modules.Inventory.Application.Reservations.Queries.GetReservations;
using OrderPro.Modules.Inventory.Domain;
using OrderPro.Modules.Inventory.Domain.Lots;
using OrderPro.Modules.Inventory.Domain.Stock;

namespace OrderPro.Modules.Inventory.Application.Reservations.Commands.ReserveStock;

public sealed record ReserveStockCommand(
    Guid ProductId,
    Guid WarehouseId,
    Guid OrderItemId,
    decimal Quantity,
    DateTime ExpiresAtUtc,
    string IdempotencyKey,
    Guid CorrelationId) : ICommand<StockReservationResponse>;

internal sealed class ReserveStockCommandValidator : AbstractValidator<ReserveStockCommand>
{
    public ReserveStockCommandValidator()
    {
        RuleFor(x => x.ProductId).NotEmpty();
        RuleFor(x => x.WarehouseId).NotEmpty();
        RuleFor(x => x.OrderItemId).NotEmpty();
        RuleFor(x => x.Quantity).GreaterThan(0);
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160);
        RuleFor(x => x.CorrelationId).NotEmpty();
    }
}

internal sealed class ReserveStockCommandHandler(
    IStockRepository stocks,
    IInventoryLotRepository lots,
    IStockReservationRepository reservations,
    IStockReservationLotAllocationRepository allocations,
    IStockMovementRepository movements,
    IOrderingClient ordering,
    IRuntimeSettingsClient runtimeSettings,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<ReserveStockCommand, StockReservationResponse>
{
    public Task<Result<StockReservationResponse>> Handle(
        ReserveStockCommand request,
        CancellationToken cancellationToken) =>
        unitOfWork.ExecuteSerializableAsync(async ct =>
        {
            bool decrement = await runtimeSettings.GetBoolAsync("ORDER_DECREMENT_STOCK", true, ct);
            bool enforce = await runtimeSettings.GetBoolAsync("ORDER_ENFORCE_STOCK", true, ct);
            if (!decrement)
            {
                return new StockReservationResponse(request.OrderItemId, request.Quantity, request.ExpiresAtUtc, true);
            }

            StockReservation? existing = await reservations.GetByIdempotencyKeyAsync(
                request.IdempotencyKey.Trim(),
                ct);

            if (existing is not null)
            {
                Stock? existingStock = await stocks.GetAsync(existing.StockId, ct);
                if (existing.OrderItemId != request.OrderItemId
                    || existing.Quantity != request.Quantity
                    || existing.ExpiresAtUtc != request.ExpiresAtUtc
                    || existingStock is null
                    || existingStock.ProductId != request.ProductId
                    || existingStock.WarehouseId != request.WarehouseId)
                {
                    return Result.Failure<StockReservationResponse>(InventoryErrors.IdempotencyConflict);
                }

                return new StockReservationResponse(existing.Id, existing.Quantity, existing.ExpiresAtUtc, true);
            }

            Result<OrderingOrderItemSnapshot> orderItem = await ordering.GetOrderItemAsync(request.OrderItemId, ct);
            if (orderItem.IsFailure)
            {
                return Result.Failure<StockReservationResponse>(
                    orderItem.Error.Code == InventoryErrors.SnapshotNotFound.Code
                        ? StockErrors.OrderItemNotFound
                        : orderItem.Error);
            }

            if (orderItem.Value.ProductId != request.ProductId)
            {
                return Result.Failure<StockReservationResponse>(StockErrors.OrderItemProductMismatch);
            }

            IReadOnlyList<StockReservation> active = await reservations.GetActiveByOrderItemAsync(request.OrderItemId, ct);
            IReadOnlyList<StockReservation> committed = await reservations.GetCommittedByOrderItemAsync(request.OrderItemId, ct);
            decimal already = active.Sum(x => x.Quantity) + committed.Sum(x => x.Quantity);
            if (already + request.Quantity > orderItem.Value.Quantity)
            {
                return Result.Failure<StockReservationResponse>(StockErrors.OrderItemQuantityExceeded);
            }

            Stock? stock = await stocks.GetByProductWarehouseAsync(request.ProductId, request.WarehouseId, ct);
            if (stock is null || !stock.IsActive)
            {
                return Result.Failure<StockReservationResponse>(StockErrors.StockNotFound);
            }

            DateTime now = clock.UtcNow;
            var today = DateOnly.FromDateTime(now);
            IReadOnlyList<InventoryLot> sellable = await lots.GetSellableAsync(
                request.ProductId,
                request.WarehouseId,
                today,
                ct);

            Result<IReadOnlyList<FefoLotAllocation>> plan = FefoAllocationPolicy.Plan(
                sellable,
                request.ProductId,
                request.WarehouseId,
                request.Quantity,
                today);

            if (plan.IsFailure)
            {
                return enforce
                    ? Result.Failure<StockReservationResponse>(plan.Error)
                    : new StockReservationResponse(request.OrderItemId, request.Quantity, request.ExpiresAtUtc, true);
            }

            Result reserveStock = stock.Reserve(request.Quantity, now);
            if (reserveStock.IsFailure)
            {
                return enforce
                    ? Result.Failure<StockReservationResponse>(reserveStock.Error)
                    : new StockReservationResponse(request.OrderItemId, request.Quantity, request.ExpiresAtUtc, true);
            }

            Result<StockReservation> reservation = StockReservation.Create(
                stock,
                request.OrderItemId,
                request.Quantity,
                request.IdempotencyKey,
                request.ExpiresAtUtc,
                now);

            if (reservation.IsFailure)
            {
                return Result.Failure<StockReservationResponse>(reservation.Error);
            }

            Result<StockMovement> movement = StockMovement.Reservation(
                stock,
                request.Quantity,
                "reservation:" + request.IdempotencyKey.Trim(),
                request.CorrelationId,
                now);

            if (movement.IsFailure)
            {
                return Result.Failure<StockReservationResponse>(movement.Error);
            }

            reservations.Insert(reservation.Value);
            foreach (FefoLotAllocation item in plan.Value)
            {
                Result reserveLot = item.Lot.Reserve(item.Quantity, today, now);
                if (reserveLot.IsFailure)
                {
                    return Result.Failure<StockReservationResponse>(reserveLot.Error);
                }

                Result<StockReservationLotAllocation> allocation = StockReservationLotAllocation.Create(
                    reservation.Value.Id,
                    item.Lot.Id,
                    item.Quantity);

                if (allocation.IsFailure)
                {
                    return Result.Failure<StockReservationResponse>(allocation.Error);
                }

                allocations.Insert(allocation.Value);
            }

            movements.Insert(movement.Value);
            return new StockReservationResponse(
                reservation.Value.Id,
                reservation.Value.Quantity,
                reservation.Value.ExpiresAtUtc,
                false);
        },
        InventoryErrors.ConcurrencyConflict,
        InventoryErrors.IdempotencyConflict,
        cancellationToken);
}
