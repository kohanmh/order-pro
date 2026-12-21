using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OrderPro.BuildingBlocks.Application.EventBus;

namespace OrderPro.BuildingBlocks.Infrastructure.Messaging.Outbox;

public static class ModuleOutboxRegistration
{
    public static void MapModuleTransactionalOutbox(this ModelBuilder builder, string schema)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentException.ThrowIfNullOrWhiteSpace(schema);
        builder.Entity<ModuleOutboxMessage>(entity =>
        {
            entity.ToTable("ModuleOutboxMessages", schema);
            entity.HasKey(message => message.Id);
            entity.Property(message => message.Contract).HasMaxLength(512);
            entity.Property(message => message.Destination).HasMaxLength(1_024);
            entity.Property(message => message.RoutingKey).HasMaxLength(255);
            entity.Property(message => message.Failure).HasMaxLength(128);
            entity.Property(message => message.EnqueuedAt).HasDefaultValueSql("SYSUTCDATETIME()");
            entity.Property(message => message.AvailableAt).HasDefaultValueSql("SYSUTCDATETIME()");
            entity.HasIndex(message => new { message.AvailableAt, message.EnqueuedAt })
                .HasFilter("[DeliveredAt] IS NULL AND [FailedAt] IS NULL");
            entity.HasIndex(message => message.DeliveredAt).HasFilter("[DeliveredAt] IS NOT NULL");
        });
    }

    public static void AddModuleTransactionalOutbox<TModule, TDbContext>(this IServiceCollection services,
        ModuleOutboxOptions options, params Type[] contracts) where TDbContext : DbContext
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(contracts);
        if (!options.Enabled)
        {
            return;
        }

        options.Validate();
        if (services.Any(descriptor => descriptor.ServiceType == typeof(ITransactionalEventPublisher<TModule>)
            || descriptor.ServiceType == typeof(ModuleOutboxContracts) && Equals(descriptor.ServiceKey, typeof(TDbContext))))
        {
            throw new InvalidOperationException($"Transactional outbox already registered for {typeof(TDbContext).Name}.");
        }

        if (contracts.Length == 0 || contracts.Any(type => !type.IsClass || type.IsAbstract || !typeof(IIntegrationEvent).IsAssignableFrom(type)))
        {
            throw new ArgumentException("An enabled outbox requires concrete integration event contracts.", nameof(contracts));
        }

        Dictionary<string, Type> eventTypes = contracts.ToDictionary(MessageUrn.ForTypeString, StringComparer.Ordinal);
        services.AddKeyedSingleton<ModuleOutboxContracts>(typeof(TDbContext), new ModuleOutboxContracts(eventTypes));
        services.AddKeyedSingleton<ModuleOutboxOptions>(typeof(TDbContext), options);
        services.AddScoped(provider => new ModuleOutboxPublisher<TModule, TDbContext>(
            provider.GetRequiredService<TDbContext>(), provider.GetRequiredKeyedService<ModuleOutboxContracts>(typeof(TDbContext))));
        services.AddScoped<ITransactionalEventPublisher<TModule>>(provider =>
            provider.GetRequiredService<ModuleOutboxPublisher<TModule, TDbContext>>());
        services.AddScoped(provider => new ModuleOutboxDispatcher<TDbContext>(
            provider.GetRequiredService<TDbContext>(), provider.GetRequiredService<IBus>(), options,
            provider.GetRequiredKeyedService<ModuleOutboxContracts>(typeof(TDbContext)),
            provider.GetRequiredService<ILogger<ModuleOutboxDispatcher<TDbContext>>>()));
        services.AddSingleton<IHostedService, ModuleOutboxWorker<TDbContext>>();
    }
}
