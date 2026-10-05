using OrderPro.BuildingBlocks.Application.EventBus;

namespace OrderPro.Modules.Ordering.IntegrationEvents;

public sealed class OrderCompletionRequestedIntegrationEvent : IntegrationEvent
{
    public OrderCompletionRequestedIntegrationEvent(
        Guid id,
        DateTime occurredOnUtc,
        Guid orderId)
        : base(id, occurredOnUtc)
    {
        OrderId = orderId;
    }

    public Guid OrderId { get; init; }
}