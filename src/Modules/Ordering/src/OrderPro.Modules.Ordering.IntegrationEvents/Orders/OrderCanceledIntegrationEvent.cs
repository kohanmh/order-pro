using OrderPro.BuildingBlocks.Application.EventBus;

namespace OrderPro.Modules.Ordering.IntegrationEvents;

[PublishedIntegrationEvent(1)]
public sealed class OrderCanceledIntegrationEvent : IntegrationEvent
{
    public OrderCanceledIntegrationEvent(
        Guid id,
        DateTime occurredOnUtc,
        Guid orderId,
        string reason)
        : base(id, occurredOnUtc)
    {
        OrderId = orderId;
        Reason = reason;
    }

    public Guid OrderId { get; init; }

    public string Reason { get; init; }
}