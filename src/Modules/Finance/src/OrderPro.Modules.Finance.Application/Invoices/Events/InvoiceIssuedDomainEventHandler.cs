using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Finance.Domain.Invoices.Events;
using OrderPro.Modules.Finance.IntegrationEvents;

namespace OrderPro.Modules.Finance.Application.Invoices.Events;

internal sealed class InvoiceIssuedDomainEventHandler(IEventBus bus)
    : DomainEventHandler<InvoiceIssuedDomainEvent>
{
    public override async Task Handle(
        InvoiceIssuedDomainEvent domainEvent,
        CancellationToken cancellationToken = default)
    {
        await bus.PublishAsync(
            new InvoiceIssuedIntegrationEvent(
                domainEvent.Id,
                domainEvent.OccurredOnUtc,
                domainEvent.OrderId,
                domainEvent.InvoiceId),
            cancellationToken);
    }
}
