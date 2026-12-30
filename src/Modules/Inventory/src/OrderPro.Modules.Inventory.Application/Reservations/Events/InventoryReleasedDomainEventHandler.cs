using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Domain.Stock.Events;
using OrderPro.Modules.Inventory.IntegrationEvents;

namespace OrderPro.Modules.Inventory.Application.Reservations.Events;

internal sealed class InventoryReleasedDomainEventHandler(ITransactionalEventPublisher<InventoryWriteModule> bus)
    : DomainEventHandler<InventoryReleasedDomainEvent>
{
    public override async Task Handle(
        InventoryReleasedDomainEvent domainEvent,
        CancellationToken cancellationToken = default)
    {
        await bus.PublishAsync(
            new InventoryReleasedIntegrationEvent(
                domainEvent.Id,
                domainEvent.OccurredOnUtc,
                domainEvent.OrderId),
            new EventDeliveryOptions { SeparateBroadcastDeliveryId = true },
            cancellationToken);
    }
}
