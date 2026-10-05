using OrderPro.BuildingBlocks.Application.EventBus;

namespace OrderPro.Modules.Inventory.IntegrationEvents;

public sealed class InventoryReleaseRequestedIntegrationEvent : IntegrationEvent
{
    public InventoryReleaseRequestedIntegrationEvent(
        Guid id,
        DateTime occurredOnUtc,
        Guid orderId,
        IReadOnlyCollection<Guid> orderItemIds)
        : base(id, occurredOnUtc)
    {
        OrderId = orderId;
        OrderItemIds = orderItemIds;
    }

    public Guid OrderId { get; init; }

    public IReadOnlyCollection<Guid> OrderItemIds { get; init; }
}