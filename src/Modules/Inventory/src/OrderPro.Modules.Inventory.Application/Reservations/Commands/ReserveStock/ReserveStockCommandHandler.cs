using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.PublicApi;
using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Domain.Stock;
using OrderPro.Modules.Ordering.PublicApi;

namespace OrderPro.Modules.Inventory.Application.Reservations.Commands.ReserveStock;

internal sealed class ReserveStockCommandHandler(
    IStockCommandRepository stocks,
    IStockReservationCommandRepository reservations,
    IStockMovementCommandRepository movements,
    IOrderingFulfillmentLookupApi orderingApi,
    IIdentityRuntimeSettingsApi identityApi,
    IDateTimeProvider clock,
    IUnitOfWork unitOfWork) : ICommandHandler<ReserveStockCommand, StockReservationResponse>
{
    public Task<Result<StockReservationResponse>> Handle(
        ReserveStockCommand request,
        CancellationToken cancellationToken) =>
        unitOfWork.ExecuteSerializableAsync(async ct =>
        {
            bool decrement = await identityApi.GetBoolRuntimeSettingAsync("ORDER_DECREMENT_STOCK", true, ct);
            bool enforce = await identityApi.GetBoolRuntimeSettingAsync("ORDER_ENFORCE_STOCK", true, ct);
            if (!decrement)
            {
                return new StockReservationResponse(request.OrderItemId, request.Quantity, request.ExpiresAtUtc, true);
            }

            if (!IdempotencyKey.TryNormalizeOptional(request.IdempotencyKey, out string canonical))
            {
                return Result.Failure<StockReservationResponse>(StockErrors.InvalidIdempotencyKey);
            }
            StockReservation? existing = await reservations.GetByIdempotencyKeyAsync(canonical, ct);

            if (existing is not null)
            {
                Stock? existingStock = await stocks.GetByIdAsync(existing.StockId, ct);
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

            Result<OrderingOrderItemLookup> orderItem = await orderingApi.GetOrderItemAsync(request.OrderItemId, ct);
            if (orderItem.IsFailure)
            {
                return Result.Failure<StockReservationResponse>(
                    orderItem.Error.Type == ErrorType.NotFound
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
                "reservation:" + canonical,
                request.CorrelationId,
                now);

            if (movement.IsFailure)
            {
                return Result.Failure<StockReservationResponse>(movement.Error);
            }

            reservations.Add(reservation.Value);
            movements.Add(movement.Value);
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
