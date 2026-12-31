using MassTransit;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using OrderPro.Modules.Identity.Domain.Users.Events;
using OrderPro.Modules.Identity.IntegrationEvents;
using OrderPro.Modules.Identity.Application.Users.Commands.RegisterUser;
using OrderPro.Modules.Identity.Application.Otps.Commands.VerifyOtp;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Identity.Domain.Devices;
using OrderPro.Modules.Identity.Domain.Devices.DeviceAccessControls;
using OrderPro.Modules.Identity.Domain.Devices.DevicePushTokens;
using OrderPro.Modules.Identity.Domain.Otps;
using OrderPro.Modules.Identity.Domain.Permissions;
using OrderPro.Modules.Identity.Domain.PushSubscriptions;
using OrderPro.Modules.Identity.Domain.Roles;
using OrderPro.Modules.Identity.Domain.RuntimeSettings;
using OrderPro.Modules.Identity.Domain.Sessions;
using OrderPro.Modules.Identity.Domain.Users;
using OrderPro.Modules.Identity.Domain.Users.UserProductCategories;
using OrderPro.Modules.Identity.Application.Abstractions.Data;
using OrderPro.Modules.Identity.Infrastructure.Settings;
using OrderPro.Modules.Identity.Application.Abstractions.Settings;
using OrderPro.Modules.Identity.Application.Abstractions.Sessions;
using OrderPro.Modules.Identity.Infrastructure.Database;
using OrderPro.Modules.Identity.Infrastructure.Devices;
using OrderPro.Modules.Identity.Infrastructure.Sessions;
using OrderPro.Modules.Identity.Infrastructure.Users.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.Modules.Identity.Infrastructure.Identity;
using OrderPro.Modules.Identity.Infrastructure.Identity.Finnotech;
using OrderPro.Modules.Identity.Application.Abstractions.Identity;
using Microsoft.Extensions.Options;
using OrderPro.BuildingBlocks.Application.Authentication;
using OrderPro.BuildingBlocks.Application.Authorization;
using OrderPro.Modules.Identity.Infrastructure.Authorization;
using OrderPro.Modules.Identity.Infrastructure.Roles;
using OrderPro.Modules.Identity.Infrastructure.Permissions;
using OrderPro.Modules.Identity.Infrastructure.PushSubscriptions;
using OrderPro.Modules.Identity.Application.Abstractions.Otps;
using OrderPro.Modules.Identity.Application.Abstractions.Catalog;
using OrderPro.Modules.Identity.Infrastructure.Catalog;
using OrderPro.Modules.Identity.Infrastructure.Otps;
using OrderPro.BuildingBlocks.Application.Messaging;
using Microsoft.Extensions.DependencyInjection.Extensions;
using OrderPro.Modules.Identity.Infrastructure.Security;
using OrderPro.Modules.Identity.Application.Abstractions.Security;

namespace OrderPro.Modules.Identity.Infrastructure;

public static class IdentityInfrastructure
{
    public static void AddIdentityInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        (string read, string write) = DbConnectionFactory.GetRequiredIsolatedConnectionStrings(configuration);
        services.AddKeyedScoped<IDbConnectionFactory>(typeof(IdentityQueryModule), (_, _) => new DbConnectionFactory(read));
        services.AddModuleReadPersistence<IdentityQueryModule>(configuration, "identity", Schemas.Identity, typeof(IdentityInfrastructure).Assembly, scanRepositories: true, normalizedSearchParameters: [], enforceSchemaOwnership: true, useKeyedReadConnection: true);
        services.Configure<KeyCloakOptions>(configuration.GetSection("Identity:KeyCloak"));
        services.Configure<IdentityInternalOptions>(configuration.GetSection(IdentityInternalOptions.SectionName));
        services.Configure<OtpOptions>(configuration.GetSection(OtpOptions.SectionName));
        services.PostConfigure<OtpOptions>(options => options.EnvironmentName = configuration["ASPNETCORE_ENVIRONMENT"] ?? "Production");
        services.Configure<CustomerRegistrationOptions>(
            configuration.GetSection(CustomerRegistrationOptions.SectionName));
        services.AddHttpContextAccessor();
        services.AddScoped<ICatalogCategoryLookup, CatalogCategoryLookup>();

        services.AddTransient<IIdentityProviderService, IdentityProviderService>();
        services.AddMemoryCache();
        services.Configure<FinnotechOptions>(configuration.GetSection(FinnotechOptions.SectionName));
        services.AddHttpClient<GolrangShahkarClient>((_, client) =>
                client.Timeout = TimeSpan.FromSeconds(Math.Clamp(
                    configuration.GetValue<int?>("GIVEAPI_TIMEOUT_SECONDS")
                        ?? configuration.GetValue("Shahkar:TimeoutSeconds", 15), 1, 120)))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
            .RemoveAllLoggers();
        services.AddHttpClient<IFinnotechTokenService, FinnotechTokenService>(ConfigureFinnotechHttpClient)
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
            .RemoveAllLoggers();
        services.AddHttpClient<FinnotechShahkarClient>(ConfigureFinnotechHttpClient)
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
            .RemoveAllLoggers();
        services.AddHttpClient<FinnotechIdentityInquiryClient>(ConfigureFinnotechHttpClient)
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
            .RemoveAllLoggers();
        services.AddHttpClient<FinnotechPostalCodeInquiryClient>(ConfigureFinnotechHttpClient)
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
            .RemoveAllLoggers();
        services.AddScoped<IShahkarVerifier, SelectingShahkarVerifier>();
        services.AddScoped<IIdentityInquiry, SelectingIdentityInquiry>();
        services.AddScoped<IPostalCodeInquiry, SelectingPostalCodeInquiry>();
        services.AddTransient<KeyCloakAuthDelegatingHandler>();

        services.Configure<EncryptionOptions>(
        configuration.GetSection(EncryptionOptions.SectionName));
        services.AddSingleton<IEncryptionService, AesEncryptionService>();
        services.AddSingleton<IHashingService, HashingService>();

        //httpclient-admin
        services.AddHttpClient<KeyCloakClient>((serviceProvider, httpClient) =>
        {
            KeyCloakOptions keyCloakOptions = serviceProvider.GetRequiredService<IOptions<KeyCloakOptions>>().Value;
            httpClient.BaseAddress = new Uri(keyCloakOptions.AdminUrl);
        }).AddHttpMessageHandler<KeyCloakAuthDelegatingHandler>();

        //httpclient - public
        services.AddHttpClient("KeycloakPublicClient", (serviceProvider, httpClient) =>
        {
            KeyCloakOptions options = serviceProvider.GetRequiredService<IOptions<KeyCloakOptions>>().Value;
            httpClient.BaseAddress = new Uri(options.TokenUrl);
        });

        services.AddScoped<IOtpSmsSender, NotificationOtpSender>();
        // EF Core - Write
        services.AddDbContext<IdentityDbContext>((sp, options) =>
            options
                .UseSqlServer(
                    write,
                    sqlServerOptions => sqlServerOptions
                        .MigrationsHistoryTable(HistoryRepository.DefaultTableName, Schemas.Identity))
                        .AddModuleDomainOutbox<IdentityDbContext>(sp));

        services.AddModuleCommandPersistence<IdentityDbContext, IUnitOfWork, IdentityUnitOfWork>();

        services.AddScoped<UserCommandRepository>();
        services.AddScoped<IUserCommandRepository>(sp => sp.GetRequiredService<UserCommandRepository>());
        services.AddScoped<IRuntimeSettingCommandRepository, RuntimeSettingCommandRepository>();
        services.AddScoped<IEnvironmentRuntimeValues>(sp => new EnvironmentRuntimeValues(
            key => ReadRuntimeValue(sp.GetRequiredService<IConfiguration>(), key),
            sp.GetRequiredService<IOptions<OtpOptions>>()));
        services.AddScoped<IRuntimeSettingReader, RuntimeSettingReader>();
        services.AddScoped<IUserProductCategoryCommandRepository>(sp => sp.GetRequiredService<UserCommandRepository>());
        services.AddScoped<IDeviceCommandRepository, DeviceCommandRepository>();
        services.AddScoped<IDeviceAccessControlCommandRepository, DeviceAccessControlCommandRepository>();
        services.AddScoped<IDevicePushTokenCommandRepository, DevicePushTokenCommandRepository>();
        services.AddScoped<ISessionCommandRepository, SessionCommandRepository>();
        services.AddScoped<ISessionCache, SessionCache>();
        services.AddScoped<ITokenSessionGate, TokenSessionGate>();
        services.AddScoped<IPushSubscriptionCommandRepository, PushSubscriptionCommandRepository>();
        services.AddScoped<IOtpAtomicOperations>(sp => sp.GetRequiredService<IdentityDbContext>());
        services.AddScoped<IOtpCommandRepository, OtpCommandRepository>();
        services.AddScoped<IOtpSettings, ConfiguredOtpSettings>();
        services.AddSingleton<ICustomerRegistrationSettings, ConfiguredCustomerRegistrationSettings>();
        services.AddSingleton<ICustomerRegistrationInquiryStore, CachedCustomerRegistrationInquiryStore>();
        services.AddScoped<IRoleCommandRepository, RoleCommandRepository>();
        services.AddScoped<IPermissionCommandRepository, PermissionCommandRepository>();

        services.AddScoped<IPermissionService, PermissionService>();

        services.AddScoped<UserRegisteredDomainEventHandler>();
        services.AddScoped<CustomerMobileConfirmedDomainEventHandler>();
        var routes = new ModuleMessagingRoutes("identity");
        routes.AddDomainHandler<UserRegisteredDomainEvent, UserRegisteredDomainEventHandler>();
        routes.AddDomainHandler<CustomerMobileConfirmedDomainEvent, CustomerMobileConfirmedDomainEventHandler>();
        routes.AddOutgoing<UserRegisteredIntegrationEvent>();
        routes.AddOutgoing<CustomerMobileConfirmedIntegrationEvent>();
        services.AddModuleMessaging<IdentityWriteModule, IdentityDbContext, IUnitOfWork>(
            routes, GetMessagingOptions(configuration), Application.AssemblyReference.Assembly);
    }

    private static string? ReadRuntimeValue(IConfiguration configuration, string key) =>
        key.StartsWith("ConnectionStrings", StringComparison.OrdinalIgnoreCase)
            ? null
            : configuration[key] ?? configuration[$"RuntimeSettings:{key}"];

    private static void ConfigureFinnotechHttpClient(IServiceProvider serviceProvider, HttpClient httpClient)
    {
        FinnotechOptions options = serviceProvider.GetRequiredService<IOptions<FinnotechOptions>>().Value;
        string baseUrl = string.IsNullOrWhiteSpace(options.BaseUrl)
            ? "https://api.finnotech.ir/"
            : options.BaseUrl.Trim();
        if (!baseUrl.EndsWith('/'))
        {
            baseUrl += "/";
        }

        if (Uri.TryCreate(baseUrl, UriKind.Absolute, out Uri? uri)
            && uri.Scheme == Uri.UriSchemeHttps)
        {
            httpClient.BaseAddress = uri;
        }

        httpClient.Timeout = TimeSpan.FromSeconds(Math.Clamp(options.TimeoutSeconds, 1, 120));
    }

    public static ModuleMessagingOptions GetMessagingOptions(IConfiguration configuration)
    {
        IConfigurationSection messaging = configuration.GetSection("Identity:Messaging");
        if (configuration.GetSection("Identity:Outbox").Exists() || configuration.GetSection("Identity:Inbox").Exists()
            || messaging.GetValue<bool>("UseConsumerOutbox") || messaging.GetValue<bool>("TransactionalOutbox:Enabled")
            || !messaging.GetValue("Unified:Enabled", true) || messaging.GetValue<bool>("Unified:ReadLegacyReceipts"))
        {
            throw new InvalidOperationException("Identity requires Unified messaging. Migrate legacy Outbox and Inbox settings first.");
        }
        var options = new ModuleMessagingOptions { Delivery = new() { BatchSize = 20, PollMilliseconds = 15_000 } };
        messaging.GetSection("Unified").Bind(options);
        return options;
    }

    public static void ConfigureConsumers(IRegistrationConfigurator registration, ModuleMessagingOptions options) =>
        registration.AddModuleEnvelopeConsumer<IdentityDbContext, IUnitOfWork>("identity", options);
}