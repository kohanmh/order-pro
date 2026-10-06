using OrderPro.BuildingBlocks.Application.EventBus;

namespace OrderPro.Modules.Ordering.IntegrationEvents;

public sealed class OrderCompletedIntegrationEvent : IntegrationEvent
{
    public OrderCompletedIntegrationEvent(
        Guid id,
        DateTime occurredOnUtc,
        Guid orderId)
        : base(id, occurredOnUtc)
    {
        OrderId = orderId;
        CorrelationId = orderId;
    }

    public Guid OrderId { get; init; }

    public Guid CorrelationId { get; init; }
}