using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.Domain.Orders;

public static class OrderLifecycle
{
    public static Result EnsureTransition(OrderStatus current, OrderStatus next)
    {
        bool allowed = (current, next) switch
        {
            (OrderStatus.Submitted, OrderStatus.Confirmed) => true,
            (OrderStatus.Submitted, OrderStatus.Cancelled) => true,
            (OrderStatus.Confirmed, OrderStatus.Cancelled) => true,
            (OrderStatus.Confirmed, OrderStatus.Shipped) => true,
            (OrderStatus.Shipped, OrderStatus.Delivered) => true,
            _ => false
        };

        return allowed ? Result.Success() : Result.Failure(OrderErrors.InvalidTransition);
    }
}
