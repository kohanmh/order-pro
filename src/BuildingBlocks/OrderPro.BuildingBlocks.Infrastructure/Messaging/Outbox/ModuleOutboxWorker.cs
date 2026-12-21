using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace OrderPro.BuildingBlocks.Infrastructure.Messaging.Outbox;

internal sealed class ModuleOutboxWorker<TDbContext>(
    IServiceScopeFactory scopes, ILogger<ModuleOutboxWorker<TDbContext>> logger) : BackgroundService
    where TDbContext : DbContext
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        long nextMaintenance = 0;
        while (!stoppingToken.IsCancellationRequested)
        {
            int delay = 1_000;
            try
            {
                await using AsyncServiceScope scope = scopes.CreateAsyncScope();
                ModuleOutboxOptions options = scope.ServiceProvider.GetRequiredKeyedService<ModuleOutboxOptions>(typeof(TDbContext));
                ModuleOutboxDispatcher<TDbContext> dispatcher = scope.ServiceProvider.GetRequiredService<ModuleOutboxDispatcher<TDbContext>>();
                delay = options.PollMilliseconds;
                if (Environment.TickCount64 >= nextMaintenance)
                {
                    nextMaintenance = Environment.TickCount64 + 30_000;
                    await dispatcher.MaintainAsync(stoppingToken);
                }

                if (await dispatcher.DispatchBatchAsync(stoppingToken) == options.BatchSize)
                {
                    delay = 1;
                }
            }
            catch (Exception error) when (!stoppingToken.IsCancellationRequested)
            {
                LogDispatcherFailure(error.GetType().Name);
            }

            await Task.Delay(delay, stoppingToken);
        }
    }

    private void LogDispatcherFailure(string errorType)
    {
        if (logger.IsEnabled(LogLevel.Error))
        {
            logger.LogError("Outbox dispatcher {Module} failed. Type: {ErrorType}", typeof(TDbContext).Name, errorType);
        }
    }
}
