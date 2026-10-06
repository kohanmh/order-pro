using OrderPro.BuildingBlocks.Application.EventBus;

namespace OrderPro.Modules.Inventory.IntegrationEvents;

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
    }

    public Guid OrderId { get; init; }

    public Guid CorrelationId => OrderId;

    public string Reason { get; init; }
}