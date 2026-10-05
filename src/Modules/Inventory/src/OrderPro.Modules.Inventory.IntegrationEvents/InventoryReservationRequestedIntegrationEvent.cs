using OrderPro.BuildingBlocks.Application.EventBus;

namespace OrderPro.Modules.Inventory.IntegrationEvents;

public sealed class InventoryReservationRequestedIntegrationEvent
    : IntegrationEvent
{
    public InventoryReservationRequestedIntegrationEvent(
        Guid id,
        DateTime occurredOnUtc,
        Guid orderId,
        IReadOnlyCollection<InventoryItemRequest> items)
        : base(id, occurredOnUtc)
    {
        OrderId = orderId;
        Items = items;
    }

    public Guid OrderId { get; init; }

    public IReadOnlyCollection<InventoryItemRequest> Items { get; init; }
}


public sealed record InventoryItemRequest(
    Guid ProductId,
    int Quantity,
    Guid OrderItemId,
    Guid? VendorBranchId);