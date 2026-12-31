using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Domain.Orders.Events;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.Modules.Ordering.IntegrationEvents;

namespace OrderPro.Modules.Ordering.Application.Orders.Events;

internal sealed class OrderCanceledDomainEventHandler(ITransactionalEventPublisher<OrderingWriteModule> bus)
    : DomainEventHandler<OrderCanceledDomainEvent>
{
    public override async Task Handle(
        OrderCanceledDomainEvent domainEvent,
        CancellationToken cancellationToken = default)
    {
        await bus.PublishAsync(
            new OrderCanceledIntegrationEvent(
                domainEvent.Id,
                domainEvent.OccurredOnUtc,
                domainEvent.OrderId,
                domainEvent.Reason),
            new EventDeliveryOptions { SeparateBroadcastDeliveryId = true },
            cancellationToken);
    }
}
