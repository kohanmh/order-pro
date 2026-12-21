using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Legacy;
using OrderPro.Modules.Customers.Infrastructure.Database;

namespace OrderPro.Modules.Customers.Infrastructure.Inbox;

internal sealed class IdempotentIntegrationEventHandler<TIntegrationEvent>(
    IIntegrationEventHandler<TIntegrationEvent> decorated,
    LegacyMessageProcessor<CustomersDbContext> processor)
    : IntegrationEventHandler<TIntegrationEvent>
    where TIntegrationEvent : IIntegrationEvent
{
    public override Task Handle(TIntegrationEvent integrationEvent, CancellationToken cancellationToken = default) =>
        processor.ExecuteInboxHandlerOnceAsync(integrationEvent.Id, decorated.GetType().Name,
            token => decorated.Handle(integrationEvent, token), cancellationToken);
}
