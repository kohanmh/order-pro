using System.Reflection;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Inbox;
using OrderPro.BuildingBlocks.Infrastructure.Composition;

namespace OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;

public static class ModuleMessagingRegistration
{
    public static void AddModuleMessaging<TModule, TDbContext, TUnitOfWork>(this IServiceCollection services,
        ModuleMessagingRoutes routes, ModuleMessagingOptions settings, Assembly? handlers = null, bool startWorkers = true, bool discoverDomainHandlers = false,
        bool discoverIntegrationHandlers = false)
        where TDbContext : DbContext where TUnitOfWork : class, ICommandUnitOfWork
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(routes);
        ArgumentNullException.ThrowIfNull(settings);
        settings.Validate();
        if (services.Any(descriptor => descriptor.ServiceType == typeof(ITransactionalEventPublisher<TModule>)
            || descriptor.ServiceType == typeof(UnifiedMessagingMaintenance<TDbContext>)))
        {
            throw new InvalidOperationException("The owning module already has a messaging registration.");
        }

        if (discoverDomainHandlers)
        {
            ModuleDomainEventRegistration.AddHandlers(services, routes, typeof(TDbContext), typeof(TUnitOfWork));
        }

        if (discoverIntegrationHandlers)
        {
            if (handlers is not null)
            {
                throw new InvalidOperationException("Discovered integration handlers must not supply a manual assembly.");
            }

            ModuleMessagingAssemblies scope = ModuleAssemblyDiscovery.ForMessaging(typeof(TDbContext), typeof(TUnitOfWork));
            ModuleIntegrationEventRegistration.InboundRegistration[] registrations =
                ModuleIntegrationEventRegistration.DiscoverInbound(scope.HandlerAssemblies);
            ModuleIntegrationEventRegistration.AddHandlers(services, routes, registrations);
            if (scope.IntegrationContracts is not null)
            {
                ModuleIntegrationEventRegistration.AddOutgoing(routes, scope.IntegrationContracts);
            }

            // Preserve the legacy single-assembly registration for current modules. Unified dispatch uses exact routes.
            Assembly[] owners = [.. registrations.Select(item => item.Handler.Assembly).Distinct()];
            handlers = owners is [Assembly owner] ? owner : scope.Application;
        }

        services.AddModuleInbox<TDbContext, TUnitOfWork>(
            handlers ?? throw new InvalidOperationException("Explicit fixture messaging requires a handler assembly."), consumerOutbox: true);
        services.TryAddScoped<ModuleIdempotencyStore<TDbContext>>();
        services.AddScoped(_ => new UnifiedDomainOutboxInterceptor<TDbContext>(routes));
        services.AddScoped(provider => new UnifiedDomainOutboxProcessor<TDbContext, TUnitOfWork>(
            provider.GetRequiredService<TDbContext>(), provider.GetRequiredService<TUnitOfWork>(), provider, routes, settings,
            provider.GetRequiredService<ModuleInboxTransactionExecutor<TDbContext, TUnitOfWork>>()));
        services.AddScoped(provider => new UnifiedMessagingRecovery<TDbContext>(
            provider.GetRequiredService<TDbContext>(), provider.GetRequiredService<TUnitOfWork>(),
            provider.GetRequiredService<ModuleIdempotencyStore<TDbContext>>(),
            provider.GetRequiredService<ILogger<UnifiedMessagingRecovery<TDbContext>>>()));
        services.AddScoped<ITransactionalEventPublisher<TModule>>(provider => new UnifiedEventPublisher<TModule, TDbContext>(
            provider.GetRequiredService<TDbContext>(), routes, settings));
        services.AddScoped(provider => new UnifiedInboxReceiver<TDbContext, TUnitOfWork>(
            provider.GetRequiredService<TDbContext>(), provider.GetRequiredService<TUnitOfWork>(), routes, settings));
        services.AddScoped(provider => new UnifiedInboxProcessor<TDbContext, TUnitOfWork>(
            provider.GetRequiredService<TDbContext>(), provider, provider.GetRequiredService<ModuleInboxTransactionExecutor<TDbContext, TUnitOfWork>>(),
            routes, settings, provider.GetRequiredService<ILogger<UnifiedInboxProcessor<TDbContext, TUnitOfWork>>>()));
        services.AddScoped(provider => new UnifiedOutboxDispatcher<TDbContext>(provider.GetRequiredService<TDbContext>(),
            provider.GetRequiredService<IBus>(), routes, settings, provider.GetRequiredService<ILogger<UnifiedOutboxDispatcher<TDbContext>>>()));
        services.AddScoped(provider => new UnifiedMessagingMaintenance<TDbContext>(provider.GetRequiredService<TDbContext>(), routes, settings));

        if (startWorkers)
        {
            services.AddSingleton<IHostedService>(provider => new UnifiedMessagingWorker<TDbContext, TUnitOfWork>(
                provider.GetRequiredService<IServiceScopeFactory>(), settings, routes,
                provider.GetRequiredService<ILogger<UnifiedMessagingWorker<TDbContext, TUnitOfWork>>>()));
        }
    }

    public static void AddModuleDomainOutbox<TDbContext>(this DbContextOptionsBuilder options, IServiceProvider services)
        where TDbContext : DbContext =>
        options.AddInterceptors(services.GetRequiredService<UnifiedDomainOutboxInterceptor<TDbContext>>());

    public static void AddModuleEnvelopeConsumer<TDbContext, TUnitOfWork>(this IRegistrationConfigurator registration, string module,
        ModuleMessagingOptions? settings = null)
        where TDbContext : DbContext where TUnitOfWork : class, ICommandUnitOfWork
    {
        settings?.Validate();
        registration.AddConsumer<UnifiedEnvelopeConsumer<TDbContext, TUnitOfWork>>().Endpoint(options =>
        {
            options.Name = ModuleMessagingRoutes.Queue(ModuleMessagingRoutes.ValidateModule(module));
            if (settings?.EnvelopePrefetchCount is int prefetch)
            {
                options.PrefetchCount = prefetch;
            }

            if (settings?.EnvelopeConcurrentMessageLimit is int concurrency)
            {
                options.ConcurrentMessageLimit = concurrency;
            }
        });
    }

    public static void AddModuleContractConsumer<TDbContext, TUnitOfWork, TEvent>(
        this IRegistrationConfigurator registration, string endpoint, string instanceId)
        where TDbContext : DbContext where TUnitOfWork : class, ICommandUnitOfWork where TEvent : class, IIntegrationEvent =>
        registration.AddConsumer<UnifiedContractConsumer<TDbContext, TUnitOfWork, TEvent>>().Endpoint(options =>
        {
            options.Name = endpoint;
            options.InstanceId = instanceId;
        });
}
