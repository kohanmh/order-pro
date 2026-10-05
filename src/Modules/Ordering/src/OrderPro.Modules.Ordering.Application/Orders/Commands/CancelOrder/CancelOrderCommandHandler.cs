using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Domain.Orders;

namespace OrderPro.Modules.Ordering.Application.Orders.Commands.CancelOrder;

internal sealed class CancelOrderCommandHandler(
    IOrderRepository orders,
    IUnitOfWork unitOfWork,
    IDateTimeProvider dateTimeProvider)
    : ICommandHandler<CancelOrderCommand>
{
    public async Task<Result> Handle(CancelOrderCommand request, CancellationToken cancellationToken)
    {
        Order? order = await orders.GetAsync(request.OrderId, cancellationToken);
        if (order is null)
        {
            return Result.Failure(OrderErrors.NotFound(request.OrderId));
        }

        if (order.Status == OrderStatus.Cancelled)
        {
            order.RecordCanceled(request.Reason);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return Result.Success();
        }

        OrderStatus from = order.Status;
        Result transitioned = order.Transition(OrderStatus.Cancelled);
        if (transitioned.IsFailure)
        {
            return transitioned;
        }

        order.RecordHistory(OrderStatusHistory.Create(
            order.Id,
            from.ToString(),
            OrderStatus.Cancelled.ToString(),
            Guid.Empty,
            HistoryKey(request.Reason),
            dateTimeProvider.UtcNow));
        order.RecordCanceled(request.Reason);

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    private static string HistoryKey(string reason)
    {
        string value = string.IsNullOrWhiteSpace(reason) ? "cancel-order" : reason.Trim();
        return value.Length <= 160 ? value : value[..160];
    }
}
