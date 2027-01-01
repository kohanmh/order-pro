using OrderPro.BuildingBlocks.Application.EventBus;

namespace OrderPro.Modules.Inventory.IntegrationEvents;

[PublishedIntegrationEvent(1)]
public sealed class InventoryReservationFailedIntegrationEvent : IntegrationEvent
{
    public InventoryReservationFailedIntegrationEvent(
        Guid id,
        DateTime occurredOnUtc,
        Guid orderId,
        string reason)
        : base(id, occurredOnUtc)
    {
        OrderId = orderId;
        Reason = reason;
        CorrelationId = orderId;
    }

    public Guid OrderId { get; init; }

    public Guid CorrelationId { get; init; }

    public string Reason { get; init; }
}