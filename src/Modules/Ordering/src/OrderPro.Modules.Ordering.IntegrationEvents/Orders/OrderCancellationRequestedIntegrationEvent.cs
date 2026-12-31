using OrderPro.BuildingBlocks.Application.EventBus;

namespace OrderPro.Modules.Ordering.IntegrationEvents;

public sealed class OrderCancellationRequestedIntegrationEvent : IntegrationEvent
{
    public OrderCancellationRequestedIntegrationEvent(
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