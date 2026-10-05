using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Inventory.Domain.Stock.Events;
using OrderPro.Modules.Inventory.IntegrationEvents;

namespace OrderPro.Modules.Inventory.Application.Reservations.Events;

internal sealed class InventoryReservedDomainEventHandler(IEventBus bus)
    : DomainEventHandler<InventoryReservedDomainEvent>
{
    public override async Task Handle(
        InventoryReservedDomainEvent domainEvent,
        CancellationToken cancellationToken = default)
    {
        await bus.PublishAsync(
            new InventoryReservedIntegrationEvent(
                domainEvent.Id,
                domainEvent.OccurredOnUtc,
                domainEvent.OrderId),
            cancellationToken);
    }
}
