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
using OrderPro.BuildingBlocks.Presentation.Endpoints;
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
using OrderPro.BuildingBlocks.Presentation.Versioning;
using OrderPro.Modules.Identity.Infrastructure.Roles;
using OrderPro.Modules.Identity.Infrastructure.Permissions;
using OrderPro.Modules.Identity.Infrastructure.PushSubscriptions;
using OrderPro.Modules.Identity.Application.Abstractions.Otps;
using OrderPro.Modules.Identity.Application.Abstractions.Catalog;
using OrderPro.Modules.Identity.Infrastructure.Catalog;
using OrderPro.Modules.Identity.Infrastructure.Otps;
using OrderPro.Modules.Identity.Infrastructure.Outbox;
using OrderPro.BuildingBlocks.Application.Messaging;
using Microsoft.Extensions.DependencyInjection.Extensions;
using OrderPro.BuildingBlocks.Infrastructure.Outbox;
using OrderPro.Modules.Identity.Infrastructure.PublicApi;
using OrderPro.Modules.Identity.Infrastructure.Security;
using OrderPro.Modules.Identity.PublicApi;
using OrderPro.Modules.Identity.Application.Abstractions.Security;

namespace OrderPro.Modules.Identity.Infrastructure;

public static class IdentityModule
{
    public static IServiceCollection AddIdentityModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDomainEventHandlers();
        services.AddEndpoints(Presentation.AssemblyReference.Assembly);
        services.AddApiVersioningConfiguration();
        services.AddInfrastructure(configuration);

        return services;
    }

    private static void AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<KeyCloakOptions>(configuration.GetSection("Identity:KeyCloak"));
        services.Configure<IdentityInternalOptions>(configuration.GetSection(IdentityInternalOptions.SectionName));
        services.Configure<OtpOptions>(configuration.GetSection(OtpOptions.SectionName));
        services.PostConfigure<OtpOptions>(options => options.EnvironmentName = configuration["ASPNETCORE_ENVIRONMENT"] ?? "Production");
        services.Configure<CustomerRegistrationOptions>(
            configuration.GetSection(CustomerRegistrationOptions.SectionName));
        services.Configure<IdentityCatalogOptions>(configuration.GetSection(IdentityCatalogOptions.SectionName));
        services.AddHttpClient<ICatalogCategoryLookup, HttpCatalogCategoryLookup>(
            "Identity.Catalog",
            (serviceProvider, httpClient) =>
            {
                IdentityCatalogOptions options = serviceProvider.GetRequiredService<IOptions<IdentityCatalogOptions>>().Value;
                if (!Uri.TryCreate(options.BaseUrl, UriKind.Absolute, out Uri? baseAddress))
                {
                    throw new InvalidOperationException("Identity:Catalog:BaseUrl is required.");
                }

                string absolute = baseAddress.AbsoluteUri;
                if (!absolute.EndsWith('/'))
                {
                    absolute += "/";
                }

                httpClient.BaseAddress = new Uri(absolute, UriKind.Absolute);
                httpClient.Timeout = TimeSpan.FromSeconds(10);
            });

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

        services.AddHttpClient<IOtpSmsSender, NotificationOtpSender>((serviceProvider, httpClient) =>
        {
            OtpOptions otp = serviceProvider.GetRequiredService<IOptions<OtpOptions>>().Value;
            if (Uri.TryCreate(otp.NotificationBaseUrl, UriKind.Absolute, out Uri? baseUrl))
            {
                string absolute = baseUrl.AbsoluteUri;
                if (!absolute.EndsWith('/'))
                {
                    absolute += "/";
                }

                httpClient.BaseAddress = new Uri(absolute, UriKind.Absolute);
            }

            httpClient.Timeout = TimeSpan.FromSeconds(10);
        });
        // EF Core - Write
        services.AddDbContext<IdentityDbContext>((sp, options) =>
            options
                .UseSqlServer(
                    configuration.GetConnectionString("WriteDatabase")!,
                    sqlServerOptions => sqlServerOptions
                        .MigrationsHistoryTable(HistoryRepository.DefaultTableName, Schemas.Identity))
                        .AddInterceptors(sp.GetRequiredService<InsertOutboxMessagesInterceptor>()));

        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<IdentityDbContext>());

        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IRuntimeSettingRepository, RuntimeSettingRepository>();
        services.AddScoped<IEnvironmentRuntimeValues, EnvironmentRuntimeValues>();
        services.AddScoped<IRuntimeSettingReader, RuntimeSettingReader>();
        services.AddScoped<IUserProductCategoryRepository, UserProductCategoryRepository>();
        services.AddScoped<IDeviceRepository, DeviceRepository>();
        services.AddScoped<IDeviceAccessControlRepository, DeviceAccessControlRepository>();
        services.AddScoped<IDevicePushTokenRepository, DevicePushTokenRepository>();
        services.AddScoped<ISessionRepository, SessionRepository>();
        services.AddScoped<ISessionCache, SessionCache>();
        services.AddScoped<ITokenSessionGate, TokenSessionGate>();
        services.AddScoped<IPushSubscriptionRepository, PushSubscriptionRepository>();
        services.AddScoped<IOtpRepository, OtpRepository>();
        services.AddScoped<IOtpSettings, ConfiguredOtpSettings>();
        services.AddSingleton<ICustomerRegistrationSettings, ConfiguredCustomerRegistrationSettings>();
        services.AddSingleton<ICustomerRegistrationInquiryStore, CachedCustomerRegistrationInquiryStore>();
        services.AddScoped<IRoleRepository, RoleRepository>();
        services.AddScoped<IPermissionRepository, PermissionRepository>();

        services.AddScoped<IPermissionService, PermissionService>();
        services.AddScoped<IIdentityApi, IdentityApi>();

        services.Configure<OutboxOptions>(configuration.GetSection("Identity:Outbox"));
        services.ConfigureOptions<ConfigureProcessOutboxJob>();
    }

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

    private static void AddDomainEventHandlers(this IServiceCollection services)
    {
        Type[] domainEventHandlers = Application.AssemblyReference.Assembly
            .GetTypes()
            .Where(t => t.IsAssignableTo(typeof(IDomainEventHandler)))
            .ToArray();

        foreach (Type domainEventHandler in domainEventHandlers)
        {
            services.TryAddScoped(domainEventHandler);

            Type domainEvent = domainEventHandler
                .GetInterfaces()
                .Single(i => i.IsGenericType)
                .GetGenericArguments()
                .Single();

            Type closedIdempotentHandler = typeof(IdempotentDomainEventHandler<>).MakeGenericType(domainEvent);

            services.Decorate(domainEventHandler, closedIdempotentHandler);
        }
    }
}
// => Migration & Update Database
//dotnet ef migrations add "Create Database" --context IdentityDbContext -o Database/Migrations  --startup-project ../../../../API/OrderPro.Api/OrderPro.Api.csproj
//dotnet ef database update --context IdentityDbContext --startup-project ../../../../API/OrderPro.Api/OrderPro.Api.csproj
//dotnet ef database update 20260929062030_AddOtpAndInstallations --context IdentityDbContext --startup-project ../../../../API/OrderPro.Api/OrderPro.Api.csproj
