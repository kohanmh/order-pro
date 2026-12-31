using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Domain.Orders.Events;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.Modules.Ordering.IntegrationEvents;

namespace OrderPro.Modules.Ordering.Application.Orders.Events;

internal sealed class OrderCompletedDomainEventHandler(ITransactionalEventPublisher<OrderingWriteModule> bus)
    : DomainEventHandler<OrderCompletedDomainEvent>
{
    public override async Task Handle(
        OrderCompletedDomainEvent domainEvent,
        CancellationToken cancellationToken = default)
    {
        await bus.PublishAsync(
            new OrderCompletedIntegrationEvent(
                domainEvent.Id,
                domainEvent.OccurredOnUtc,
                domainEvent.OrderId),
            new EventDeliveryOptions { SeparateBroadcastDeliveryId = true },
            cancellationToken);
    }
}
