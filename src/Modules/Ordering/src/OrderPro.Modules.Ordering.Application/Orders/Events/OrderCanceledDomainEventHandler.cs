using OrderPro.Modules.Ordering.Domain.Orders.Events;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Ordering.IntegrationEvents;

namespace OrderPro.Modules.Ordering.Application.Orders.Events;

internal sealed class OrderCanceledDomainEventHandler(IEventBus bus)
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
            cancellationToken);
    }
}
