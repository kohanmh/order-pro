using OrderPro.BuildingBlocks.Application.EventBus;

namespace OrderPro.Modules.Inventory.IntegrationEvents;

[PublishedIntegrationEvent(1)]
public sealed class InventoryReleasedIntegrationEvent : IntegrationEvent
{
    public InventoryReleasedIntegrationEvent(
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