using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.Domain.Orders;

public static class OrderLifecycle
{
    public static Result EnsureTransition(OrderStatus current, OrderStatus next)
    {
        bool allowed = (current, next) switch
        {
            (OrderStatus.Pending, OrderStatus.Approved) => true,
            (OrderStatus.Pending, OrderStatus.Cancelled) => true,
            (OrderStatus.Pending, OrderStatus.Rejected) => true,
            (OrderStatus.Approved, OrderStatus.Processing) => true,
            (OrderStatus.Approved, OrderStatus.Shipped) => true,
            (OrderStatus.Approved, OrderStatus.Cancelled) => true,
            (OrderStatus.Approved, OrderStatus.Rejected) => true,
            (OrderStatus.Processing, OrderStatus.PartiallyShipped) => true,
            (OrderStatus.Processing, OrderStatus.Shipped) => true,
            (OrderStatus.Processing, OrderStatus.Cancelled) => true,
            (OrderStatus.PartiallyShipped, OrderStatus.Shipped) => true,
            (OrderStatus.PartiallyShipped, OrderStatus.PartiallyDelivered) => true,
            (OrderStatus.Shipped, OrderStatus.PartiallyDelivered) => true,
            (OrderStatus.Shipped, OrderStatus.Delivered) => true,
            (OrderStatus.PartiallyDelivered, OrderStatus.Delivered) => true,
            _ => false
        };

        return allowed ? Result.Success() : Result.Failure(OrderErrors.InvalidTransition);
    }
}
