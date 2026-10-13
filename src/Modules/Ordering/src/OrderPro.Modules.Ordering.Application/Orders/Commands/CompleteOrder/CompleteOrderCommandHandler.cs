using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.Domain.Orders;

namespace OrderPro.Modules.Ordering.Application.Orders.Commands.CompleteOrder;

internal sealed class CompleteOrderCommandHandler(
    IOrderRepository orders,
    ICartRepository carts,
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

        await ConsumeMatchingCartAsync(order, cancellationToken);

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

    private async Task ConsumeMatchingCartAsync(Order order, CancellationToken cancellationToken)
    {
        IReadOnlyList<Cart> owned = await carts.ListOwnedAsync(order.UserId, cancellationToken);
        Cart? cart = owned.FirstOrDefault(x =>
            x.CustomerId == order.CustomerId
            && x.StoreId == order.StoreId
            && x.Items.Any());
        if (cart is null)
        {
            return;
        }

        HashSet<(Guid ProductId, Guid? Branch)> lines =
        [
            .. order.Lines.Select(x => (x.ProductId, x.VendorBranchId))
        ];
        CartItem[] consumed = cart.Items
            .Where(item => lines.Contains((item.ProductId, item.VendorBranchId)))
            .ToArray();
        if (consumed.Length == 0)
        {
            return;
        }

        carts.RemoveItems(consumed);
        foreach (CartItem item in consumed)
        {
            cart.RemoveItem(item);
        }

        if (cart.Items.Count == 0)
        {
            cart.SetCoupons([], dateTimeProvider.UtcNow);
        }

        cart.Touch(dateTimeProvider.UtcNow);
    }
}
