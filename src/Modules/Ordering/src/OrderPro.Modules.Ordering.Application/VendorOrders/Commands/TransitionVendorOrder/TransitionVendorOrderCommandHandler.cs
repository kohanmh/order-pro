using OrderPro.Modules.Ordering.Domain.RoutingOperations;
using OrderPro.Modules.Ordering.Domain.VendorOrders;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;
using OrderPro.Modules.Ordering.Application.Abstractions.Inventory;
using OrderPro.Modules.Ordering.Domain.Orders;

namespace OrderPro.Modules.Ordering.Application.VendorOrders.Commands.TransitionVendorOrder;

internal sealed class TransitionVendorOrderCommandHandler(
    IVendorOrderRepository vendorOrders,
    IOrderRepository orders,
    IRoutingOperationRepository operations,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock,
    IOrderStockReservationCoordinator stockReservation) : ICommandHandler<TransitionVendorOrderCommand, VendorOrderResponse>
{
    public async Task<Result<VendorOrderResponse>> Handle(
        TransitionVendorOrderCommand request,
        CancellationToken cancellationToken)
    {
        string action = request.Action.Trim().ToLowerInvariant();
        Result<EvaluatedIdempotency> evaluated = await OrderingIdempotency.EvaluateAsync(
            operations,
            "vendor-order-transition",
            request.IdempotencyKey,
            new { id = request.VendorOrderId, Action = action, request.RowVersion },
            cancellationToken);
        if (evaluated.IsFailure)
        {
            return Result.Failure<VendorOrderResponse>(evaluated.Error);
        }

        VendorOrder? entity = await vendorOrders.GetAsync(request.VendorOrderId, cancellationToken);
        if (entity is null)
        {
            return Result.Failure<VendorOrderResponse>(VendorOrderErrors.NotFound(request.VendorOrderId));
        }

        if (evaluated.Value.ShouldReplay)
        {
            return VendorOrderMaps.Map(entity, true);
        }

        Result version = RowVersionParser.EnsureMatch(entity.RowVersion, request.RowVersion);
        if (version.IsFailure)
        {
            return Result.Failure<VendorOrderResponse>(version.Error);
        }

        if (action is "cancel" or "reject" or "cancelled" or "rejected")
        {
            return await unitOfWork.ExecuteSerializableAsync(async ct =>
            {
                VendorOrder? locked = await vendorOrders.GetAsync(request.VendorOrderId, ct);
                if (locked is null)
                {
                    return Result.Failure<VendorOrderResponse>(VendorOrderErrors.NotFound(request.VendorOrderId));
                }

                Order? order = await orders.GetAsync(locked.OrderId, ct);
                if (order?.InventoryReservationMode == InventoryReservationMode.DistributorAtomic)
                {
                    Result released = await stockReservation.CancelBeforeDispatchAsync(
                        locked.OrderId,
                        locked.Id,
                        action,
                        request.IdempotencyKey,
                        ct);
                    if (released.IsFailure)
                    {
                        return Result.Failure<VendorOrderResponse>(released.Error);
                    }
                }

                Result transitioned = locked.Transition(action, clock.UtcNow);
                if (transitioned.IsFailure)
                {
                    return Result.Failure<VendorOrderResponse>(transitioned.Error);
                }

                OrderingIdempotency.Claim(
                    operations,
                    evaluated.Value,
                    "vendor-order-transition",
                    locked.Id,
                    clock.UtcNow);

                return VendorOrderMaps.Map(locked, false);
            },
            VendorOrderErrors.ConcurrencyConflict,
            VendorOrderErrors.Conflict,
            cancellationToken);
        }

        Result transitioned = entity.Transition(action, clock.UtcNow);
        if (transitioned.IsFailure)
        {
            return Result.Failure<VendorOrderResponse>(transitioned.Error);
        }

        OrderingIdempotency.Claim(
            operations,
            evaluated.Value,
            "vendor-order-transition",
            entity.Id,
            clock.UtcNow);

        Result save = await unitOfWork.SaveAsync(
            VendorOrderErrors.ConcurrencyConflict,
            VendorOrderErrors.Conflict,
            cancellationToken);

        return save.IsFailure
            ? Result.Failure<VendorOrderResponse>(save.Error)
            : VendorOrderMaps.Map(entity, false);
    }
}
