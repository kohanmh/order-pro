using MassTransit;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Legacy;
using OrderPro.Modules.Customers.Infrastructure.Database;

namespace OrderPro.Modules.Customers.Infrastructure.Inbox;

internal sealed class IntegrationEventConsumer<TIntegrationEvent>(LegacyMessageProcessor<CustomersDbContext> processor)
    : IConsumer<TIntegrationEvent> where TIntegrationEvent : IntegrationEvent
{
    public Task Consume(ConsumeContext<TIntegrationEvent> context) =>
        processor.StoreInboxAsync(context.Message, context.CancellationToken);
}
