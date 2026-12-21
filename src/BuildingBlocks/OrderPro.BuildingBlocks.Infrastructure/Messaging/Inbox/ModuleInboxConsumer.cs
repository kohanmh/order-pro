using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using OrderPro.BuildingBlocks.Application.Data;
using MassTransit;
using MassTransit.EntityFrameworkCoreIntegration;
using Microsoft.Extensions.Logging;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Infrastructure.Inbox;

namespace OrderPro.BuildingBlocks.Infrastructure.Messaging.Inbox;

internal sealed class ModuleInboxConsumer<TDbContext, TUnitOfWork, T>(
    IServiceProvider services,
    ModuleInboxHandlers<TDbContext> handlerAssembly,
    ModuleInboxTransactionExecutor<TDbContext, TUnitOfWork> transaction,
    ILogger<ModuleInboxConsumer<TDbContext, TUnitOfWork, T>> logger) : IConsumer<T> where TDbContext : DbContext
    where TUnitOfWork : class, ICommandUnitOfWork
    where T : class, IIntegrationEvent
{
    public async Task Consume(ConsumeContext<T> context)
    {
        if (context.Message.Id == Guid.Empty || context.MessageId is null || context.MessageId == Guid.Empty)
        {
            throw new InvalidOperationException("Both transport MessageId and the logical integration event Id are required.");
        }

        if (!context.TryGetPayload<DbTransactionContext>(out DbTransactionContext? outboxTransaction))
        {
            throw new InvalidOperationException("The module consumer requires the EF Consumer Outbox middleware.");
        }

        transaction.Bind(outboxTransaction.TransactionId);
        long started = Stopwatch.GetTimestamp();
        try
        {
            if (context.ReceiveContext.Redelivered || context.GetRedeliveryCount() > 0)
            {
                ModuleInboxDiagnostics.Redeliveries.Add(1, new KeyValuePair<string, object?>("db.context", handlerAssembly.ModuleName));
            }

            if (logger.IsEnabled(LogLevel.Debug))
            {
                logger.LogDebug("Inbox {Module} received message {MessageId} for event {EventId}, correlation {CorrelationId}",
                    handlerAssembly.ModuleName, context.MessageId, context.Message.Id, context.CorrelationId);
            }

            IIntegrationEventHandler[] handlers = [.. IntegrationEventHandlersFactory.GetHandlers(
                typeof(T), services, handlerAssembly.Assembly)];
            if (handlers.Length != 1)
            {
                throw new InvalidOperationException($"Expected one integration event handler for {typeof(T).Name}.");
            }

            await handlers[0].Handle(context.Message, context.CancellationToken);
            context.CancellationToken.ThrowIfCancellationRequested();
            transaction.EnsureCanCommit();
        }
        catch
        {
            // MassTransit rolls back the transaction. Remove tracked changes before a retry starts.
            transaction.DiscardChanges();
            throw;
        }
        finally
        {
            transaction.Release();
            ModuleInboxDiagnostics.Duration.Record(Stopwatch.GetElapsedTime(started).TotalMilliseconds,
                new KeyValuePair<string, object?>("db.context", handlerAssembly.ModuleName));
        }
    }
}
