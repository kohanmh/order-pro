using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Inventory.Domain.Stock.Events;

public sealed class InventoryReservationFailedDomainEvent(Guid orderId, string reason) : DomainEvent
{
    public Guid OrderId { get; init; } = orderId;
    public string Reason { get; init; } = reason;
}
