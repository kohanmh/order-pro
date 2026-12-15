using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Versioning;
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
using OrderPro.Modules.Notification.Infrastructure.Inbox;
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
using OrderPro.Modules.Notification.Application.PublicApi;
using OrderPro.Modules.Notification.PublicApi;

namespace OrderPro.Modules.Notification.Infrastructure;

public static class NotificationModule
{
    public static IServiceCollection AddNotificationModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddIntegrationEventHandlers();
        services.AddEndpoints(Presentation.AssemblyReference.Assembly);
        services.AddApiVersioningConfiguration();
        services.AddInfrastructure(configuration);
        services.AddScoped<INotificationApi, NotificationApi>();
        return services;
    }

    public static void ConfigureConsumers(IRegistrationConfigurator registrationConfigurator, string instanceId)
    {
        registrationConfigurator.AddConsumer<IntegrationEventConsumer<OrderPlacedNotificationRequestedIntegrationEvent>>()
            .Endpoint(c => c.InstanceId = instanceId);
    }

    private static void AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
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
        services.Configure<InboxOptions>(configuration.GetSection("Notification:Inbox"));
        services.ConfigureOptions<ConfigureProcessInboxJob>();

        services.AddHttpClient("Notification.WebPush", client => client.Timeout = TimeSpan.FromSeconds(15))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { UseProxy = false });

        services.AddHttpClient("Notification.Ghasedak", client => client.Timeout = TimeSpan.FromSeconds(10))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { UseProxy = false })
            .ConfigureAdditionalHttpMessageHandlers(RemoveSmsResilienceHandlers);

        services.AddHttpClient("Notification.Fava", client => client.Timeout = TimeSpan.FromSeconds(10))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { UseProxy = false, AllowAutoRedirect = false })
            .ConfigureAdditionalHttpMessageHandlers(RemoveSmsResilienceHandlers);

        services
            .AddHttpClient<IIdentityDirectory, IdentityDirectory>("Notification.Identity", (serviceProvider, httpClient) =>
            {
                IdentityDirectoryOptions options = serviceProvider.GetRequiredService<IOptions<IdentityDirectoryOptions>>().Value;
                if (!Uri.TryCreate(options.BaseUrl, UriKind.Absolute, out Uri? baseAddress))
                {
                    throw new InvalidOperationException("Notification:Identity:BaseUrl is required.");
                }

                string absolute = baseAddress.AbsoluteUri;
                if (!absolute.EndsWith('/'))
                {
                    absolute += "/";
                }

                httpClient.BaseAddress = new Uri(absolute, UriKind.Absolute);
                httpClient.Timeout = TimeSpan.FromSeconds(10);
            });

        services.AddDbContext<NotificationDbContext>(options =>
            options.UseSqlServer(
                configuration.GetConnectionString("WriteDatabase")!,
                sql => sql.MigrationsHistoryTable(HistoryRepository.DefaultTableName, Schemas.Notification)));

        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<NotificationDbContext>());
        services.AddScoped<IDeliveryRepository, DeliveryRepository>();
        services.AddScoped<IChannelSender, WebPushSender>();
        services.AddScoped<ISmsProviderSender, GhasedakSmsSender>();
        services.AddScoped<ISmsProviderSender, FavaSmsSender>();
        services.AddScoped<IChannelSender, SmsChannelSender>();
        services.AddScoped<IChannelSender, SmtpEmailSender>();
        services.AddSingleton<IVapidPublicKey, ConfiguredVapidPublicKey>();
        services
            .AddHttpClient<IMarketingGate, HttpMarketingGate>("Notification.MarketingIntel", ConfigureMarketingHttp);
        services
            .AddHttpClient<ICampaignOutcomeClient, HttpCampaignOutcomeClient>("Notification.CampaignOutcome", ConfigureMarketingHttp);
    }

    private static void ConfigureMarketingHttp(IServiceProvider serviceProvider, HttpClient httpClient)
    {
        MarketingGateOptions gate = serviceProvider.GetRequiredService<IOptions<MarketingGateOptions>>().Value;
        if (!Uri.TryCreate(gate.BaseUrl, UriKind.Absolute, out Uri? baseAddress))
        {
            return;
        }

        string absolute = baseAddress.AbsoluteUri;
        if (!absolute.EndsWith('/'))
        {
            absolute += "/";
        }

        httpClient.BaseAddress = new Uri(absolute, UriKind.Absolute);
        httpClient.Timeout = TimeSpan.FromSeconds(5);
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

    private static void AddIntegrationEventHandlers(this IServiceCollection services)
    {
        Type[] integrationEventHandlers = Presentation.AssemblyReference.Assembly
            .GetTypes()
            .Where(t => t.IsAssignableTo(typeof(IIntegrationEventHandler)))
            .ToArray();

        foreach (Type integrationEventHandler in integrationEventHandlers)
        {
            services.TryAddScoped(integrationEventHandler);

            Type integrationEvent = integrationEventHandler
                .GetInterfaces()
                .Single(i => i.IsGenericType)
                .GetGenericArguments()
                .Single();

            Type closedIdempotentHandler =
                typeof(IdempotentIntegrationEventHandler<>).MakeGenericType(integrationEvent);

            services.Decorate(integrationEventHandler, closedIdempotentHandler);
        }
    }
}
// => Migration & Update Database
//dotnet ef migrations add "Create Database" --context NotificationDbContext -o Database/Migrations  --startup-project ../../../../API/OrderPro.Api/OrderPro.Api.csproj
//dotnet ef database update --context NotificationDbContext --startup-project ../../../../API/OrderPro.Api/OrderPro.Api.csproj
