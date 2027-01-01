using OrderPro.BuildingBlocks.Application.Idempotency;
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
    IVendorOrderCommandRepository vendorOrders,
    IOrderCommandRepository orders,
    IBusinessIdempotency<OrderingWriteModule> operations,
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

        if (evaluated.Value.ShouldReplay)
        {
            return await ReplayAsync(evaluated.Value.ResourceId, cancellationToken);
        }

        return await OrderingIdempotency.ExecuteResourceAsync(
            operations, evaluated.Value, unitOfWork,
            async (claim, ct) =>
            {
                VendorOrder? entity = await vendorOrders.GetByIdAsync(request.VendorOrderId, ct);
                if (entity is null)
                {
                    return Result.Failure<VendorOrderResponse>(VendorOrderErrors.NotFound(request.VendorOrderId));
                }
                Result version = RowVersionParser.EnsureMatch(entity.RowVersion, request.RowVersion);
                if (version.IsFailure)
                {
                    return Result.Failure<VendorOrderResponse>(version.Error);
                }

                if (action is "cancel" or "reject" or "cancelled" or "rejected")
                {
                    Order? order = await orders.GetByIdAsync(entity.OrderId, ct);
                    if (order?.InventoryReservationMode == InventoryReservationMode.DistributorAtomic)
                    {
                        Result released = await stockReservation.CancelBeforeDispatchAsync(entity.OrderId, entity.Id, action, request.IdempotencyKey, ct);
                        if (released.IsFailure)
                        {
                            return Result.Failure<VendorOrderResponse>(released.Error);
                        }
                    }
                }
                Result transitioned = entity.Transition(action, clock.UtcNow);
                if (transitioned.IsFailure)
                {
                    return Result.Failure<VendorOrderResponse>(transitioned.Error);
                }

                claim(entity.Id);

                Result save = await unitOfWork.SaveAsync(
                    VendorOrderErrors.ConcurrencyConflict,
                    VendorOrderErrors.Conflict,
                    ct);

                return save.IsFailure
                    ? Result.Failure<VendorOrderResponse>(save.Error)
                    : VendorOrderMaps.Map(entity, false);
            }, ReplayAsync, VendorOrderErrors.ConcurrencyConflict, VendorOrderErrors.Conflict, cancellationToken);

        async Task<Result<VendorOrderResponse>> ReplayAsync(Guid replayId, CancellationToken ct)
        {
            VendorOrder? entity = await vendorOrders.GetByIdAsync(request.VendorOrderId, ct);
            return entity is null
                ? Result.Failure<VendorOrderResponse>(VendorOrderErrors.NotFound(request.VendorOrderId))
                : VendorOrderMaps.Map(entity, true);
        }
    }
}