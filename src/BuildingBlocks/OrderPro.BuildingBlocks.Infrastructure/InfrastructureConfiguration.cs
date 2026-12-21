using MassTransit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using OrderPro.BuildingBlocks.Application.Authentication;
using OrderPro.BuildingBlocks.Application.Caching;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Infrastructure.Authentication;
using OrderPro.BuildingBlocks.Infrastructure.Authorization;
using OrderPro.BuildingBlocks.Infrastructure.Caching;
using OrderPro.BuildingBlocks.Infrastructure.Clock;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.BuildingBlocks.Infrastructure.EventBus;
using OrderPro.BuildingBlocks.Infrastructure.Messaging;
using OrderPro.BuildingBlocks.Infrastructure.Outbox;
using OrderPro.BuildingBlocks.Infrastructure.Storage;
using Quartz;
using StackExchange.Redis;

namespace OrderPro.BuildingBlocks.Infrastructure;

public static class InfrastructureConfiguration
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        string serviceName,
        Action<IRegistrationConfigurator, string>[] moduleConfigureConsumers,
        RabbitMqSettings rabbitMqSettings,
        string databaseConnectionString,
        string redisConnectionString,
        IConfiguration configuration)
    {
        services.AddAuthenticationInternal();
        services.AddAuthorizationInternal();
        services.AddModuleMessagingTelemetry(serviceName, configuration);

        services.TryAddSingleton<IDateTimeProvider, DateTimeProvider>();
        services.TryAddSingleton<IDateTimeZoneConverter, DateTimeZoneConverter>();

        //Outbox
        services.TryAddSingleton<IEventBus, EventBus.EventBus>();
        services.TryAddSingleton<InsertOutboxMessagesInterceptor>();
        // Dapper - Read
        services.AddScoped<IDbConnectionFactory>(_ => new DbConnectionFactory(databaseConnectionString));
        //Quartz
        services.AddQuartz(configurator =>
        {
            var scheduler = Guid.NewGuid();
            configurator.SchedulerId = $"default-id-{scheduler}";
            configurator.SchedulerName = $"default-name-{scheduler}";
        });
        //Redis
        try
        {
            IConnectionMultiplexer connectionMultiplexer = ConnectionMultiplexer.Connect(redisConnectionString);
            services.TryAddSingleton(connectionMultiplexer);

            services.AddStackExchangeRedisCache(options =>
                options.ConnectionMultiplexerFactory = () => Task.FromResult(connectionMultiplexer));
        }
        catch
        {
            services.AddDistributedMemoryCache();
        }

        services.TryAddSingleton<ICacheService, CacheService>();
        services.TryAddSingleton<IRevokedSessionStore, RevokedSessionStore>();
        services.AddTransient<VisitorStoreSessionForwardingHandler>();
        services.AddStorage(configuration);

        services.AddMassTransit(configure =>
        {
            string instanceId = serviceName.ToLowerInvariant().Replace(".", "-");
            foreach (Action<IRegistrationConfigurator, string> configureConsumers in moduleConfigureConsumers)
            {
                configureConsumers(configure, instanceId);
            }

            configure.SetKebabCaseEndpointNameFormatter();

            // Lets saga continuation events (e.g. InventoryReserved) retry when they race ahead of
            // PlaceOrderSaga instance creation (OnMissingInstance → Fault).
            configure.AddConfigureEndpointsCallback((_, endpoint) =>
            {
                endpoint.UseMessageRetry(retry =>
                {
                    retry.Ignore<OperationCanceledException>();
                    retry.Intervals(100, 500, 1000, 2000, 5000, 10000);
                });
            });

            configure.UsingRabbitMq((context, cfg) =>
            {
                ApplyRabbitMqHost(cfg, rabbitMqSettings);
                cfg.ConfigureEndpoints(context);
            });
        });

        services.AddQuartzHostedService(options => options.WaitForJobsToComplete = true);

        return services;
    }

    private static void ApplyRabbitMqHost(IRabbitMqBusFactoryConfigurator cfg, RabbitMqSettings rabbitMqSettings)
    {
        var uri = new Uri(rabbitMqSettings.Host);
        string host = string.IsNullOrWhiteSpace(uri.Host) ? "localhost" : uri.Host;
        ushort port = uri.IsDefaultPort ? (ushort)5672 : (ushort)uri.Port;
        string vhost = "/";
        if (!string.IsNullOrWhiteSpace(uri.AbsolutePath) && uri.AbsolutePath != "/")
        {
            vhost = uri.AbsolutePath.Trim('/');
        }

        cfg.Host(host, port, vhost, h =>
        {
            h.Username(rabbitMqSettings.Username);
            h.Password(rabbitMqSettings.Password);
        });
    }
}
