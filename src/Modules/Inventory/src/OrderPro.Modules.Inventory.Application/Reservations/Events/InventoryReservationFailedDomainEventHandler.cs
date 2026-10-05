using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Inventory.Domain.Stock.Events;
using OrderPro.Modules.Inventory.IntegrationEvents;

namespace OrderPro.Modules.Inventory.Application.Reservations.Events;

internal sealed class InventoryReservationFailedDomainEventHandler(IEventBus bus)
    : DomainEventHandler<InventoryReservationFailedDomainEvent>
{
    public override async Task Handle(
        InventoryReservationFailedDomainEvent domainEvent,
        CancellationToken cancellationToken = default)
    {
        await bus.PublishAsync(
            new InventoryReservationFailedIntegrationEvent(
                domainEvent.Id,
                domainEvent.OccurredOnUtc,
                domainEvent.OrderId,
                domainEvent.Reason),
            cancellationToken);
    }
}
