using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.Domain.Orders.Events;

public sealed class OrderCanceledDomainEvent(Guid orderId, string reason) : DomainEvent
{
    public Guid OrderId { get; init; } = orderId;
    public string Reason { get; init; } = reason;
}
