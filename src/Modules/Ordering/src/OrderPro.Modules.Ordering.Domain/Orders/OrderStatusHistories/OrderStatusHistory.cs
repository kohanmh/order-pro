using OrderPro.Modules.Ordering.Domain.Orders;

namespace OrderPro.Modules.Ordering.Domain.Orders.OrderStatusHistories;

public sealed class OrderStatusHistory
{
    private OrderStatusHistory()
    {
    }

    private OrderStatusHistory(
        Guid id,
        Guid orderId,
        OrderStatus fromStatus,
        OrderStatus toStatus,
        Guid actorId,
        string idempotencyKey,
        DateTime now)
    {
        Id = id;
        OrderId = orderId;
        FromStatus = fromStatus;
        ToStatus = toStatus;
        ActorId = actorId;
        IdempotencyKey = idempotencyKey;
        OccurredAtUtc = now;
    }

    public Guid Id { get; private set; }
    public Guid OrderId { get; private set; }
    public OrderStatus FromStatus { get; private set; }
    public OrderStatus ToStatus { get; private set; }
    public Guid ActorId { get; private set; }
    public DateTime OccurredAtUtc { get; private set; }
    public string IdempotencyKey { get; private set; } = null!;

    public Order Order { get; private set; } = null!;

    public static OrderStatusHistory Create(
        Guid orderId,
        OrderStatus fromStatus,
        OrderStatus toStatus,
        Guid actorId,
        string idempotencyKey,
        DateTime now)
    {
        return new OrderStatusHistory(
            Guid.NewGuid(),
            orderId,
            fromStatus,
            toStatus,
            actorId,
            idempotencyKey.Trim(),
            now);
    }
}
