using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.Domain.Carts.CartItems;
using OrderPro.Modules.Ordering.Domain.Orders;
using OrderPro.Modules.Ordering.Domain.Orders.OrderStatusHistories;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Abstractions.Inventory;

namespace OrderPro.Modules.Ordering.Application.Orders.Commands.CompleteOrder;

internal sealed class CompleteOrderCommandHandler(
    IOrderCommandRepository orders,
    ICartCommandRepository carts,
    IUnitOfWork unitOfWork,
    IDateTimeProvider dateTimeProvider,
    IOrderStockReservationCoordinator stockReservation)
    : ICommandHandler<CompleteOrderCommand>
{
    public async Task<Result> Handle(CompleteOrderCommand request, CancellationToken cancellationToken)
    {
        Order? preview = await orders.GetByIdAsync(request.OrderId, cancellationToken);
        if (preview?.InventoryReservationMode == InventoryReservationMode.DistributorAtomic)
        {
            return await unitOfWork.ExecuteSingleFlushSerializableAsync(
                ct => CompleteLoadedAsync(request, persist: false, ct),
                OrderErrors.ConcurrencyConflict,
                OrderErrors.Conflict,
                cancellationToken);
        }

        return await CompleteLoadedAsync(request, persist: true, cancellationToken);
    }

    private async Task<Result> CompleteLoadedAsync(
        CompleteOrderCommand request,
        bool persist,
        CancellationToken cancellationToken)
    {
        Order? order = await orders.GetByIdAsync(request.OrderId, cancellationToken);
        if (order is null)
        {
            return Result.Failure(OrderErrors.NotFound(request.OrderId));
        }

        if (order.Status == OrderStatus.Cancelled)
        {
            return Result.Success();
        }

        await ConsumeMatchingCartAsync(order, cancellationToken);

        if (order.Status is OrderStatus.Approved
            or OrderStatus.Processing
            or OrderStatus.PartiallyShipped
            or OrderStatus.Shipped
            or OrderStatus.PartiallyDelivered
            or OrderStatus.Delivered)
        {
            if (!persist)
            {
                return Result.Success();
            }

            return await unitOfWork.SaveAsync(
                OrderErrors.ConcurrencyConflict,
                OrderErrors.Conflict,
                cancellationToken);
        }

        string historyKey = $"complete-order:{order.Id:D}";
        if (order.StatusHistory.Any(history =>
                string.Equals(history.IdempotencyKey, historyKey, StringComparison.Ordinal)))
        {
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
            from,
            OrderStatus.Approved,
            Guid.Empty,
            historyKey,
            dateTimeProvider.UtcNow));
        order.RecordCompleted();

        if (order.InventoryReservationMode == InventoryReservationMode.DistributorAtomic)
        {
            Result ready = await stockReservation.MarkReadyToSendAsync(order.Id, cancellationToken);
            if (ready.IsFailure)
            {
                return ready;
            }
        }

        if (!persist)
        {
            return Result.Success();
        }

        return await unitOfWork.SaveAsync(
            OrderErrors.ConcurrencyConflict,
            OrderErrors.Conflict,
            cancellationToken);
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
