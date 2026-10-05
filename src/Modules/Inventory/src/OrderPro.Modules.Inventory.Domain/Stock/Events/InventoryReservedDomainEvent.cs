using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Inventory.Domain.Stock.Events;

public sealed class InventoryReservedDomainEvent(Guid orderId) : DomainEvent
{
    public Guid OrderId { get; init; } = orderId;
}
