using MassTransit;
using Microsoft.EntityFrameworkCore;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.EventBus;

namespace OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;

internal sealed class UnifiedEnvelopeConsumer<TDbContext, TUnitOfWork>(UnifiedInboxReceiver<TDbContext, TUnitOfWork> receiver)
    : IConsumer<ModuleMessageEnvelope> where TDbContext : DbContext where TUnitOfWork : class, ICommandUnitOfWork
{
    public Task Consume(ConsumeContext<ModuleMessageEnvelope> context)
    {
        if (context.MessageId != context.Message.MessageId)
        {
            throw new InvalidOperationException("The routed envelope does not match the transport message id.");
        }

        return receiver.ReceiveAsync(context.Message, context.CancellationToken);
    }
}

internal sealed class UnifiedContractConsumer<TDbContext, TUnitOfWork, TEvent>(UnifiedInboxReceiver<TDbContext, TUnitOfWork> receiver)
    : IConsumer<TEvent> where TDbContext : DbContext where TUnitOfWork : class, ICommandUnitOfWork where TEvent : class, IIntegrationEvent
{
    public Task Consume(ConsumeContext<TEvent> context) => receiver.ReceiveContractAsync(context);
}
