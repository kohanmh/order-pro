using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data;

namespace OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;

internal sealed class UnifiedMessagingWorker<TDbContext, TUnitOfWork>(IServiceScopeFactory scopes,
    ModuleMessagingOptions settings, ModuleMessagingRoutes routes, ILogger<UnifiedMessagingWorker<TDbContext, TUnitOfWork>> logger)
    : BackgroundService where TDbContext : DbContext where TUnitOfWork : class, ICommandUnitOfWork
{
    protected override Task ExecuteAsync(CancellationToken stoppingToken) =>
        Task.WhenAll([
            .. Enumerable.Range(0, settings.InboxWorkerCount).Select(index => RunLaneAsync(inbox: true, index == 0, stoppingToken)),
            .. Enumerable.Range(0, settings.OutboxWorkerCount).Select(_ => RunLaneAsync(inbox: false, maintain: false, stoppingToken))]);

    private async Task RunLaneAsync(bool inbox, bool maintain, CancellationToken ct)
    {
        long nextMaintenance = 0;
        ConfirmationDispatchWindow? confirmationWindow = !inbox && settings.ConfirmationInFlightLimit > 0
            ? new ConfirmationDispatchWindow()
            : null;
        int priorityBurst = inbox ? settings.ConfirmationInboxPriorityBurst : settings.ConfirmationOutboxPriorityBurst;
        // A module without inbound business routes can only receive valid confirmation rows.
        // Keep its ordinary fail/claim path for old rows without probing a second class each turn.
        ConfirmationPriority? priority = priorityBurst > 0 && (!inbox || routes.Inbound.Count != 0)
            ? new ConfirmationPriority(priorityBurst)
            : null;
        while (!ct.IsCancellationRequested)
        {
            int delay = settings.Delivery.PollMilliseconds;
            try
            {
                await using AsyncServiceScope scope = scopes.CreateAsyncScope();
                if (maintain && Environment.TickCount64 >= nextMaintenance)
                {
                    nextMaintenance = Environment.TickCount64 + 30_000;
                    try
                    {
                        await scope.ServiceProvider.GetRequiredService<UnifiedMessagingMaintenance<TDbContext>>().RunAsync(ct);
                    }
                    catch (Exception exception) when (!ct.IsCancellationRequested && PersistenceExceptionClassifier.IsDeadlockVictim(exception))
                    {
                        // Maintenance statements commit individually. A deadlock must not cause
                        // this lane to rerun the whole batch before it can process another message.
                        LogFailure(exception);
                    }
                }

                int count = inbox
                    ? await scope.ServiceProvider.GetRequiredService<UnifiedInboxProcessor<TDbContext, TUnitOfWork>>()
                        .ProcessBatchAsync(ct, priority)
                    : await scope.ServiceProvider.GetRequiredService<UnifiedOutboxDispatcher<TDbContext>>()
                        .DispatchBatchAsync(ct, confirmationWindow, priority);
                if (maintain && routes.Domain.Count != 0)
                {
                    await scope.ServiceProvider.GetRequiredService<UnifiedDomainOutboxProcessor<TDbContext, TUnitOfWork>>().ProcessAsync(ct);
                }

                if (count == 0)
                {
                    UnifiedMessagingDiagnostics.IdleDelay.Record(delay, new("module", routes.Module),
                        new("lane", inbox ? "inbox" : "outbox"));
                }

                if (count == settings.Delivery.BatchSize)
                {
                    delay = 1;
                }
            }
            catch (Exception exception) when (!ct.IsCancellationRequested)
            {
                LogFailure(exception);
            }

            await Task.Delay(delay, ct);
        }
    }

    private void LogFailure(Exception exception)
    {
        if (logger.IsEnabled(LogLevel.Warning))
        {
            logger.LogWarning("Messaging {Module} worker operation postponed. Type: {Failure}; SQL error: {SqlErrorNumber}",
                routes.Module, exception.GetType().Name, PersistenceExceptionClassifier.Classify(exception).ProviderErrorNumber);
        }
    }
}
