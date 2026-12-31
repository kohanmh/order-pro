using OrderPro.Modules.Finance.Application.Abstractions.Data;
using OrderPro.Modules.Finance.Domain.Invoices.Events;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.Modules.Finance.IntegrationEvents;

namespace OrderPro.Modules.Finance.Application.Invoices.Events;

internal sealed class InvoiceIssuedDomainEventHandler(ITransactionalEventPublisher<FinanceWriteModule> bus)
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
            new EventDeliveryOptions { SeparateBroadcastDeliveryId = true },
            cancellationToken);
    }
}
