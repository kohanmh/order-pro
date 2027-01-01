using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Ordering.Domain;
using OrderPro.Modules.Ordering.Domain.Orders;
using OrderPro.Modules.Ordering.Domain.Orders.OrderStatusHistories;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;
using OrderPro.Modules.Ordering.Application.Abstractions.Inventory;
using OrderPro.Modules.Ordering.Application.Carts;

namespace OrderPro.Modules.Ordering.Application.Orders.Commands.TransitionOrder;

internal sealed class TransitionOrderCommandHandler(
    IOrderCommandRepository orders,
    IBusinessIdempotency<OrderingWriteModule> operations,
    IUnitOfWork unitOfWork,
    IDateTimeProvider dateTimeProvider,
    IOrderStockReservationCoordinator stockReservation) : ICommandHandler<TransitionOrderCommand, OrderStateResponse>
{
    public async Task<Result<OrderStateResponse>> Handle(
        TransitionOrderCommand request,
        CancellationToken cancellationToken)
    {
        Result<string> key = RoutingOperationGuard.NormalizeKey(request.IdempotencyKey);
        if (key.IsFailure)
        {
            return Result.Failure<OrderStateResponse>(key.Error);
        }

        var fingerprintSource = new { request.OrderId, request.Action, request.RowVersion };
        string fingerprint = IdempotencyFingerprint.Compute(fingerprintSource);
        IdempotencyDecision decision = await RoutingOperationGuard.EvaluateAsync(
            operations,
            "transition_order",
            key.Value,
            fingerprint,
            cancellationToken);

        Result<Guid?> replay = CartIdempotency.ReplayOrProceed(decision);
        if (replay.IsFailure)
        {
            return Result.Failure<OrderStateResponse>(replay.Error);
        }

        if (replay.Value.HasValue)
        {
            if (replay.Value.Value != request.OrderId)
            {
                return Result.Failure<OrderStateResponse>(OrderingErrors.IdempotencyConflict);
            }

            Order? replayed = await orders.GetByIdAsync(request.OrderId, cancellationToken);
            return replayed is null
                ? Result.Failure<OrderStateResponse>(OrderErrors.NotFound(request.OrderId))
                : new OrderStateResponse(
                    replayed.Id,
                    OrderStatusDisplay.ToFa(replayed.Status),
                    RowVersionParser.ToBase64(replayed.RowVersion),
                    true);
        }

        if (!OrderStatusParser.TryParse(request.Action, out OrderStatus next))
        {
            return Result.Failure<OrderStateResponse>(OrderErrors.InvalidTransition);
        }

        if (next is OrderStatus.Cancelled or OrderStatus.Rejected
            && string.IsNullOrWhiteSpace(request.Reason))
        {
            return Result.Failure<OrderStateResponse>(OrderErrors.InvalidTransition);
        }

        return await unitOfWork.ExecuteSerializableAsync(
            ct => OrderingIdempotency.ExecuteWithinTransactionAsync(
                operations, decision, async (claim, token) =>
                {
                Order? order = await orders.GetByIdAsync(request.OrderId, token);
                if (order is null)
                {
                    return Result.Failure<OrderStateResponse>(OrderErrors.NotFound(request.OrderId));
                }

                Result version = RowVersionParser.EnsureMatch(order.RowVersion, request.RowVersion);
                if (version.IsFailure)
                {
                    return Result.Failure<OrderStateResponse>(version.Error);
                }

                if (next is OrderStatus.Cancelled or OrderStatus.Rejected
                    && order.InventoryReservationMode == InventoryReservationMode.DistributorAtomic)
                {
                    Result released = await stockReservation.CancelBeforeDispatchAsync(
                        order.Id,
                        null,
                        request.Reason ?? "order-cancelled",
                        key.Value,
                        ct);
                    if (released.IsFailure)
                    {
                        return Result.Failure<OrderStateResponse>(released.Error);
                    }
                }

                OrderStatus from = order.Status;
                Result transitioned = order.Transition(next);
                if (transitioned.IsFailure)
                {
                    return Result.Failure<OrderStateResponse>(transitioned.Error);
                }

                DateTime now = dateTimeProvider.UtcNow;
                order.RecordHistory(OrderStatusHistory.Create(
                    order.Id,
                    from,
                    next,
                    request.ActorUserId,
                    key.Value,
                    now));

                await unitOfWork.SaveChangesAsync(token);
                claim(order.Id);

                return new OrderStateResponse(
                    order.Id,
                    OrderStatusDisplay.ToFa(order.Status),
                    RowVersionParser.ToBase64(order.RowVersion),
                    false);
                },
                async (replayId, token) =>
                {
            if (replayId != request.OrderId)
            {
                return Result.Failure<OrderStateResponse>(OrderingErrors.IdempotencyConflict);
            }

            Order? replayed = await orders.GetByIdAsync(request.OrderId, token);
            return replayed is null
                ? Result.Failure<OrderStateResponse>(OrderErrors.NotFound(request.OrderId))
                : new OrderStateResponse(
                    replayed.Id,
                    OrderStatusDisplay.ToFa(replayed.Status),
                    RowVersionParser.ToBase64(replayed.RowVersion),
                    true);
                }, ct),
            OrderErrors.ConcurrencyConflict,
            OrderErrors.Conflict,
            cancellationToken);
    }
}
