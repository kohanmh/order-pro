using System.Reflection;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using OrderPro.Modules.Notification.Application.Abstractions.Channels;
using OrderPro.Modules.Notification.Application.Abstractions.Data;
using OrderPro.Modules.Notification.Application.Abstractions.Identity;
using OrderPro.Modules.Notification.Application.Abstractions.Security;
using OrderPro.Modules.Notification.Domain.Deliveries;
using OrderPro.Modules.Notification.Infrastructure.Channels;
using OrderPro.Modules.Notification.Infrastructure.Database;
using OrderPro.Modules.Notification.Infrastructure.Deliveries;
using OrderPro.Modules.Notification.Infrastructure.DeliveryJobs;
using OrderPro.Modules.Notification.Infrastructure.Identity;
using OrderPro.Modules.Notification.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Http.Resilience;
using MassTransit;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.Modules.Notification.IntegrationEvents;

namespace OrderPro.Modules.Notification.Infrastructure;

public static class NotificationInfrastructure
{
    public static void AddNotificationInfrastructure(this IServiceCollection services, IConfiguration configuration, Assembly handlers)
    {
        (string read, string write) = DbConnectionFactory.GetRequiredIsolatedConnectionStrings(configuration);
        services.AddKeyedScoped<IDbConnectionFactory>(typeof(NotificationQueryModule), (_, _) => new DbConnectionFactory(read));
        services.AddModuleReadPersistence<NotificationQueryModule>(configuration, "notification", Schemas.Notification,
            typeof(NotificationInfrastructure).Assembly, scanRepositories: true, normalizedSearchParameters: [],
            enforceSchemaOwnership: true, useKeyedReadConnection: true);
        // Publish the module-owned default to the generic runtime-settings store.
        if (string.IsNullOrWhiteSpace(configuration["RuntimeSettings:SMS_PROVIDER"]))
        {
            configuration["RuntimeSettings:SMS_PROVIDER"] = configuration["Notification:Sms:Provider"] ?? "ghasedak";
        }
        services.Configure<IdentityDirectoryOptions>(configuration.GetSection(IdentityDirectoryOptions.SectionName));
        services.Configure<VapidOptions>(configuration.GetSection(VapidOptions.SectionName));
        services.Configure<SmsOptions>(configuration.GetSection(SmsOptions.SectionName));
        services.Configure<FavaSmsOptions>(configuration.GetSection(FavaSmsOptions.SectionName));
        services.Configure<EmailOptions>(configuration.GetSection(EmailOptions.SectionName));
        services.Configure<DeliveryJobOptions>(configuration.GetSection(DeliveryJobOptions.SectionName));
        services.Configure<NotificationInternalOptions>(configuration.GetSection(NotificationInternalOptions.SectionName));
        services.Configure<MarketingGateOptions>(configuration.GetSection(MarketingGateOptions.SectionName));
        services.ConfigureOptions<ConfigureProcessDeliveriesJob>();

        services.AddHttpClient("Notification.WebPush", client => client.Timeout = TimeSpan.FromSeconds(15))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { UseProxy = false });

        services.AddHttpClient("Notification.Ghasedak", client => client.Timeout = TimeSpan.FromSeconds(10))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { UseProxy = false })
            .ConfigureAdditionalHttpMessageHandlers(RemoveSmsResilienceHandlers);

        services.AddHttpClient("Notification.Fava", client => client.Timeout = TimeSpan.FromSeconds(10))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { UseProxy = false, AllowAutoRedirect = false })
            .ConfigureAdditionalHttpMessageHandlers(RemoveSmsResilienceHandlers);

        services.AddScoped<IIdentityDirectory, IdentityDirectory>();
        services.AddHttpContextAccessor();
        services.AddScoped<INotificationCaller, NotificationCaller>();

        services.AddDbContext<NotificationDbContext>((sp, options) =>
            options.UseSqlServer(
                write,
                sql => sql.MigrationsHistoryTable(HistoryRepository.DefaultTableName, Schemas.Notification))
                .AddModuleDomainOutbox<NotificationDbContext>(sp));

        services.AddModuleCommandPersistence<NotificationDbContext, IUnitOfWork, NotificationUnitOfWork>();
        services.AddScoped<IDeliveryLease>(sp => sp.GetRequiredService<NotificationDbContext>());
        services.AddScoped<IDeliveryCommandRepository, DeliveryCommandRepository>();
        services.AddScoped<IChannelSender, WebPushSender>();
        services.AddScoped<ISmsProviderSender, GhasedakSmsSender>();
        services.AddScoped<ISmsProviderSender, FavaSmsSender>();
        services.AddScoped<IChannelSender, SmsChannelSender>();
        services.AddScoped<IChannelSender, SmtpEmailSender>();
        services.AddSingleton<IVapidPublicKey, ConfiguredVapidPublicKey>();
        services.AddScoped<IMarketingGate, MarketingGate>();
        services.AddScoped<ICampaignOutcomeClient, CampaignOutcomeClient>();
        foreach (Type handler in handlers.GetTypes().Where(type => !type.IsAbstract && type.IsAssignableTo(typeof(IIntegrationEventHandler))))
        {
            services.TryAddScoped(handler);
        }

        var routes = new ModuleMessagingRoutes("notification", preserveLegacyTypedInbox: true);
        routes.AddInboxHandler<OrderPlacedNotificationRequestedIntegrationEvent>(handlers, "ordering", "notification.order-placed");
        services.AddModuleMessaging<NotificationWriteModule, NotificationDbContext, IUnitOfWork>(
            routes, MessagingOptions(configuration), handlers);
    }

    private static void RemoveSmsResilienceHandlers(IList<DelegatingHandler> handlers, IServiceProvider _)
    {
        // SMS POSTs must never inherit global hedging/retries from other modules.
        for (int index = handlers.Count - 1; index >= 0; index--)
        {
            if (handlers[index] is ResilienceHandler)
            {
                handlers[index].Dispose();
                handlers.RemoveAt(index);
            }
        }
    }

    public static ModuleMessagingOptions MessagingOptions(IConfiguration configuration)
    {
        int poll = configuration.GetValue("Notification:Inbox:IntervalInSeconds", 5) * 1000;
        int batch = configuration.GetValue("Notification:Inbox:BatchSize", 50);
        var options = new ModuleMessagingOptions { Delivery = new() { BatchSize = batch, PollMilliseconds = poll } };
        configuration.GetSection("Notification:Messaging:Unified").Bind(options);
        return options;
    }

    public static void ConfigureConsumers(IRegistrationConfigurator registration, string instanceId, ModuleMessagingOptions options)
    {
        registration.AddModuleEnvelopeConsumer<NotificationDbContext, IUnitOfWork>("notification", options);
        registration.AddModuleContractConsumer<NotificationDbContext, IUnitOfWork, OrderPlacedNotificationRequestedIntegrationEvent>(
            "order-placed-notification-requested-integration-event", instanceId);
    }
}