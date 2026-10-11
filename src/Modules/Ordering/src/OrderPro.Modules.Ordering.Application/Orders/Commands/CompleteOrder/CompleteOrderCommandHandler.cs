using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Domain.Orders;

namespace OrderPro.Modules.Ordering.Application.Orders.Commands.CompleteOrder;

internal sealed class CompleteOrderCommandHandler(
    IOrderRepository orders,
    IUnitOfWork unitOfWork,
    IDateTimeProvider dateTimeProvider)
    : ICommandHandler<CompleteOrderCommand>
{
    public async Task<Result> Handle(CompleteOrderCommand request, CancellationToken cancellationToken)
    {
        Order? order = await orders.GetAsync(request.OrderId, cancellationToken);
        if (order is null)
        {
            return Result.Failure(OrderErrors.NotFound(request.OrderId));
        }

        if (order.Status is OrderStatus.Approved
            or OrderStatus.Processing
            or OrderStatus.PartiallyShipped
            or OrderStatus.Shipped
            or OrderStatus.PartiallyDelivered
            or OrderStatus.Delivered)
        {
            order.RecordCompleted();
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return Result.Success();
        }

        OrderStatus from = order.Status;
        Result transitioned = order.Transition(OrderStatus.Approved);
        if (transitioned.IsFailure)
        {
            return transitioned;
        }

        order.RecordHistory(OrderStatusHistory.Create(
            order.Id,
            from.ToString(),
            OrderStatus.Approved.ToString(),
            Guid.Empty,
            "complete-order",
            dateTimeProvider.UtcNow));
        order.RecordCompleted();

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
