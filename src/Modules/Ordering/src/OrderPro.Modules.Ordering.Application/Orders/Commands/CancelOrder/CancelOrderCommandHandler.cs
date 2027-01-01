using OrderPro.Modules.Ordering.Domain.Orders;
using OrderPro.Modules.Ordering.Domain.Orders.OrderStatusHistories;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Abstractions.Inventory;

namespace OrderPro.Modules.Ordering.Application.Orders.Commands.CancelOrder;

internal sealed class CancelOrderCommandHandler(
    IOrderCommandRepository orders,
    IUnitOfWork unitOfWork,
    IDateTimeProvider dateTimeProvider,
    IOrderStockReservationCoordinator stockReservation)
    : ICommandHandler<CancelOrderCommand>
{
    public async Task<Result> Handle(CancelOrderCommand request, CancellationToken cancellationToken)
    {
        Order? preview = await orders.GetByIdAsync(request.OrderId, cancellationToken);
        if (preview is null)
        {
            return Result.Failure(OrderErrors.NotFound(request.OrderId));
        }

        if (preview.InventoryReservationMode != InventoryReservationMode.DistributorAtomic)
        {
            return await CancelLegacyAsync(request, cancellationToken);
        }

        return await unitOfWork.ExecuteSingleFlushSerializableAsync(async ct =>
        {
            Order? order = await orders.GetByIdAsync(request.OrderId, ct);
            if (order is null)
            {
                return Result.Failure(OrderErrors.NotFound(request.OrderId));
            }

            if (order.Status == OrderStatus.Cancelled)
            {
                return Result.Success();
            }

            if (order.Status != OrderStatus.Pending)
            {
                return Result.Success();
            }

            Result released = await stockReservation.CancelBeforeDispatchAsync(
                order.Id,
                null,
                "order-cancelled",
                $"cancel-order:{order.Id:D}",
                ct);
            if (released.IsFailure)
            {
                return released;
            }

            return await ApplyCancelAsync(order, request.Reason);
        },
        OrderErrors.ConcurrencyConflict,
        OrderErrors.Conflict,
        cancellationToken);
    }

    private async Task<Result> CancelLegacyAsync(CancelOrderCommand request, CancellationToken cancellationToken)
    {
        Order? order = await orders.GetByIdAsync(request.OrderId, cancellationToken);
        if (order is null)
        {
            return Result.Failure(OrderErrors.NotFound(request.OrderId));
        }

        if (order.Status == OrderStatus.Cancelled || order.Status != OrderStatus.Pending)
        {
            return Result.Success();
        }

        Result applied = await ApplyCancelAsync(order, request.Reason);
        if (applied.IsFailure)
        {
            return applied;
        }

        return await unitOfWork.SaveAsync(
            OrderErrors.ConcurrencyConflict,
            OrderErrors.Conflict,
            cancellationToken);
    }

    private Task<Result> ApplyCancelAsync(Order order, string reason)
    {
        string historyKey = $"cancel-order:{order.Id:D}";
        if (order.StatusHistory.Any(history =>
                string.Equals(history.IdempotencyKey, historyKey, StringComparison.Ordinal)))
        {
            return Task.FromResult(Result.Success());
        }

        OrderStatus from = order.Status;
        Result transitioned = order.Transition(OrderStatus.Cancelled);
        if (transitioned.IsFailure)
        {
            return Task.FromResult(transitioned);
        }

        order.RecordHistory(OrderStatusHistory.Create(
            order.Id,
            from,
            OrderStatus.Cancelled,
            Guid.Empty,
            historyKey,
            dateTimeProvider.UtcNow));
        order.RecordCanceled(reason);
        return Task.FromResult(Result.Success());
    }
}
