using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OrderPro.BuildingBlocks.Application.Data;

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
        while (!ct.IsCancellationRequested)
        {
            int delay = settings.Delivery.PollMilliseconds;
            try
            {
                await using AsyncServiceScope scope = scopes.CreateAsyncScope();
                if (maintain && Environment.TickCount64 >= nextMaintenance)
                {
                    await scope.ServiceProvider.GetRequiredService<UnifiedMessagingMaintenance<TDbContext>>().RunAsync(ct);
                    nextMaintenance = Environment.TickCount64 + 30_000;
                }

                int count = inbox
                    ? await scope.ServiceProvider.GetRequiredService<UnifiedInboxProcessor<TDbContext, TUnitOfWork>>().ProcessBatchAsync(ct)
                    : await scope.ServiceProvider.GetRequiredService<UnifiedOutboxDispatcher<TDbContext>>().DispatchBatchAsync(ct);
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
                LogFailure(exception.GetType().Name);
            }

            await Task.Delay(delay, ct);
        }
    }

    private void LogFailure(string failure)
    {
        if (logger.IsEnabled(LogLevel.Warning))
        {
            logger.LogWarning("Messaging {Module} worker postponed. Type: {Failure}", routes.Module, failure);
        }
    }
}
