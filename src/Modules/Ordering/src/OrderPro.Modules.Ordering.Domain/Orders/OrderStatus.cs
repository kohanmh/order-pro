namespace OrderPro.Modules.Ordering.Domain.Orders;

public enum OrderStatus
{
    Draft = 1,
    Submitted = 2,
    Confirmed = 3,
    Cancelled = 4,
    Shipped = 5,
    Delivered = 6
}
