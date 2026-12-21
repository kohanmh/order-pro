using System.Data;
using System.Reflection;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.EventBus;

namespace OrderPro.BuildingBlocks.Infrastructure.Messaging.Inbox;

public static class ModuleInboxRegistration
{
    public static void MapModuleConsumerOutbox(this ModelBuilder builder, string schema)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.AddInboxStateEntity(entity => entity.ToTable("InboxState", schema));
        builder.AddOutboxStateEntity(entity => entity.ToTable("OutboxState", schema));
        builder.AddOutboxMessageEntity(entity => entity.ToTable("OutboxMessage", schema));
    }

    public static void AddModuleInbox<TDbContext, TUnitOfWork>(this IServiceCollection services,
        Assembly handlerAssembly, bool consumerOutbox)
        where TDbContext : DbContext
        where TUnitOfWork : class, ICommandUnitOfWork
    {
        ArgumentNullException.ThrowIfNull(services);
        if (services.Any(descriptor => descriptor.ServiceType == typeof(ModuleInboxHandlers<TDbContext>)))
        {
            throw new InvalidOperationException($"Inbox already registered for {typeof(TDbContext).Name}.");
        }

        services.AddSingleton(new ModuleInboxHandlers<TDbContext>(handlerAssembly));
        if (consumerOutbox)
        {
            services.AddMetrics();
            services.AddScoped<ModuleInboxTransactionExecutor<TDbContext, TUnitOfWork>>();
            services.Replace(ServiceDescriptor.Scoped<ITransactionExecutor<TUnitOfWork>>(provider =>
                provider.GetRequiredService<ModuleInboxTransactionExecutor<TDbContext, TUnitOfWork>>()));
        }
    }

    public static void ConfigureModuleConsumerOutbox<TDbContext>(this IBusRegistrationConfigurator bus)
        where TDbContext : DbContext
    {
        ArgumentNullException.ThrowIfNull(bus);
        bus.AddEntityFrameworkOutbox<TDbContext>(options =>
        {
            options.UseSqlServer(false);
            options.IsolationLevel = IsolationLevel.Serializable;
        });
    }

    public static void AddModuleInboxConsumer<TDbContext, TUnitOfWork, TEvent>(
        this IBusRegistrationConfigurator bus, string endpointName, string instanceId)
        where TDbContext : DbContext
        where TUnitOfWork : class, ICommandUnitOfWork
        where TEvent : class, IIntegrationEvent
    {
        ArgumentNullException.ThrowIfNull(bus);
        bus.AddConsumer<ModuleInboxConsumer<TDbContext, TUnitOfWork, TEvent>, ModuleInboxConsumerDefinition<TDbContext, TUnitOfWork, TEvent>>()
            .Endpoint(endpoint =>
            {
                endpoint.Name = endpointName;
                endpoint.InstanceId = instanceId;
            });
    }
}
