

namespace OrderPro.Modules.Ordering.Domain.Orders;

public enum OrderStatus
{
    Draft = 0,
    Pending = 1,
    Approved = 2,
    Processing = 3,
    PartiallyShipped = 4,
    Shipped = 5,
    PartiallyDelivered = 6,
    Delivered = 7,
    Cancelled = 8,
    Rejected = 9
}
