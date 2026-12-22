using OrderPro.Modules.Engagement.Domain.Banners;
using OrderPro.Modules.Engagement.Domain.DiscountReservations;
using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Domain.DiscountUsages;
using OrderPro.Modules.Engagement.Domain.PromotionReservations;
using OrderPro.Modules.Engagement.Domain.Promotions;
using OrderPro.Modules.Engagement.Domain.PushCampaigns;
using OrderPro.Modules.Engagement.Domain.PushCampaigns.CampaignMutationReceipts;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.Modules.Engagement.Application.Abstractions.Catalog;
using OrderPro.Modules.Engagement.Application.Abstractions.Customers;
using OrderPro.Modules.Engagement.Application.Abstractions.Pricing;
using OrderPro.Modules.Engagement.Application.Abstractions.MarketingIntel;
using OrderPro.Modules.Engagement.Application.Abstractions.Ordering;
using OrderPro.Modules.Engagement.Infrastructure.MarketingIntel;
using OrderPro.Modules.Engagement.Infrastructure.Ordering;
using OrderPro.Modules.Engagement.Application.Abstractions.Security;
using OrderPro.Modules.Engagement.Application.Abstractions.Data;
using OrderPro.Modules.Engagement.Application.Abstractions.Discounts;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.GetMobilePromotionStatus;
using OrderPro.Modules.Engagement.Application.Abstractions.Media;
using OrderPro.Modules.Engagement.Application.Abstractions.Notifications;
using OrderPro.Modules.Engagement.Infrastructure.Notifications;
using OrderPro.Modules.Engagement.Infrastructure.Banners;
using OrderPro.Modules.Engagement.Infrastructure.Campaigns;
using OrderPro.Modules.Engagement.Infrastructure.Catalog;
using OrderPro.Modules.Engagement.Infrastructure.Customers;
using OrderPro.Modules.Engagement.Infrastructure.Pricing;
using OrderPro.Modules.Engagement.Infrastructure.Http;
using OrderPro.Modules.Engagement.Infrastructure.Database;
using OrderPro.Modules.Engagement.Infrastructure.Discounts;
using OrderPro.Modules.Engagement.Infrastructure.Media;
using OrderPro.Modules.Engagement.Infrastructure.Promotions;
using OrderPro.Modules.Engagement.Infrastructure.PublicApi;
using OrderPro.Modules.Engagement.PublicApi;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Presentation.Versioning;

namespace OrderPro.Modules.Engagement.Infrastructure;

public static class EngagementModule
{
    public static IServiceCollection AddEngagementModule(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddEndpoints(Presentation.AssemblyReference.Assembly);
        services.AddApiVersioningConfiguration();
        services.AddInfrastructure(configuration);

        return services;
    }

    private static void AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        string databaseConnectionString = configuration.GetConnectionString("WriteDatabase")!;

        services.AddHttpContextAccessor();
        services.AddTransient<AuthTokenHandler>();

        services.Configure<CatalogClientOptions>(configuration.GetSection(CatalogClientOptions.SectionName));
        services
            .AddHttpClient<ICatalogClient, CatalogHttpClient>("Engagement.Catalog", (serviceProvider, httpClient) =>
            {
                CatalogClientOptions options = serviceProvider
                    .GetRequiredService<IOptions<CatalogClientOptions>>().Value;
                if (!Uri.TryCreate(options.BaseUrl, UriKind.Absolute, out Uri? baseAddress))
                {
                    throw new InvalidOperationException("Engagement:Catalog:BaseUrl is required.");
                }

                string absolute = baseAddress.AbsoluteUri;
                if (!absolute.EndsWith('/'))
                {
                    absolute += "/";
                }

                httpClient.BaseAddress = new Uri(absolute, UriKind.Absolute);
                httpClient.Timeout = TimeSpan.FromSeconds(5);
            }).AddHttpMessageHandler<AuthTokenHandler>();

        services.Configure<PricingClientOptions>(configuration.GetSection(PricingClientOptions.SectionName));
        services
            .AddHttpClient<IPricingClient, PricingHttpClient>("Engagement.Pricing", (serviceProvider, httpClient) =>
            {
                PricingClientOptions options = serviceProvider
                    .GetRequiredService<IOptions<PricingClientOptions>>().Value;
                if (!Uri.TryCreate(options.BaseUrl, UriKind.Absolute, out Uri? pricingBase))
                {
                    throw new InvalidOperationException("Engagement:Pricing:BaseUrl is required.");
                }

                string absolute = pricingBase.AbsoluteUri;
                if (!absolute.EndsWith('/'))
                {
                    absolute += "/";
                }

                httpClient.BaseAddress = new Uri(absolute, UriKind.Absolute);
                httpClient.Timeout = TimeSpan.FromSeconds(5);
            }).AddHttpMessageHandler<AuthTokenHandler>();

        services.Configure<CustomersClientOptions>(configuration.GetSection(CustomersClientOptions.SectionName));
        services.Configure<EngagementInternalOptions>(configuration.GetSection(EngagementInternalOptions.SectionName));
        services
            .AddHttpClient<ICustomersClient, CustomersHttpClient>("Engagement.Customers", (serviceProvider, httpClient) =>
            {
                CustomersClientOptions options = serviceProvider
                    .GetRequiredService<IOptions<CustomersClientOptions>>().Value;
                if (!Uri.TryCreate(options.BaseUrl, UriKind.Absolute, out Uri? baseAddress))
                {
                    throw new InvalidOperationException("Engagement:Customers:BaseUrl is required.");
                }

                string absolute = baseAddress.AbsoluteUri;
                if (!absolute.EndsWith('/'))
                {
                    absolute += "/";
                }

                httpClient.BaseAddress = new Uri(absolute, UriKind.Absolute);
                httpClient.Timeout = TimeSpan.FromSeconds(5);
            });

        services.Configure<MarketingIntelClientOptions>(configuration.GetSection(MarketingIntelClientOptions.SectionName));
        services
            .AddHttpClient<IMarketingIntelAudience, MarketingIntelHttpClient>("Engagement.MarketingIntel", (serviceProvider, httpClient) =>
            {
                MarketingIntelClientOptions options = serviceProvider
                    .GetRequiredService<IOptions<MarketingIntelClientOptions>>().Value;
                if (!Uri.TryCreate(options.BaseUrl, UriKind.Absolute, out Uri? baseAddress))
                {
                    return;
                }

                string absolute = baseAddress.AbsoluteUri;
                if (!absolute.EndsWith('/'))
                {
                    absolute += "/";
                }

                httpClient.BaseAddress = new Uri(absolute, UriKind.Absolute);
                httpClient.Timeout = TimeSpan.FromSeconds(10);
            });
        services.Configure<NotificationClientOptions>(configuration.GetSection(NotificationClientOptions.SectionName));
        services
            .AddHttpClient<INotificationClient, NotificationHttpClient>("Engagement.Notification", (serviceProvider, httpClient) =>
            {
                NotificationClientOptions options = serviceProvider
                    .GetRequiredService<IOptions<NotificationClientOptions>>().Value;
                if (!Uri.TryCreate(options.BaseUrl, UriKind.Absolute, out Uri? baseAddress))
                {
                    throw new InvalidOperationException("Engagement:Notification:BaseUrl is required.");
                }

                string absolute = baseAddress.AbsoluteUri;
                if (!absolute.EndsWith('/'))
                {
                    absolute += "/";
                }

                httpClient.BaseAddress = new Uri(absolute, UriKind.Absolute);
                httpClient.Timeout = TimeSpan.FromSeconds(15);
            });

        services.Configure<OrderingClientOptions>(configuration.GetSection(OrderingClientOptions.SectionName));
        services
            .AddHttpClient<IOrderingClient, OrderingHttpClient>("Engagement.Ordering", (serviceProvider, httpClient) =>
            {
                OrderingClientOptions options = serviceProvider
                    .GetRequiredService<IOptions<OrderingClientOptions>>().Value;
                if (!Uri.TryCreate(options.BaseUrl, UriKind.Absolute, out Uri? baseAddress))
                {
                    throw new InvalidOperationException("Engagement:Ordering:BaseUrl is required.");
                }

                string absolute = baseAddress.AbsoluteUri;
                if (!absolute.EndsWith('/'))
                {
                    absolute += "/";
                }

                httpClient.BaseAddress = new Uri(absolute, UriKind.Absolute);
                httpClient.Timeout = TimeSpan.FromSeconds(10);
            });

        services.AddSingleton<IPushMediaStore>(serviceProvider =>
        {
            IHostEnvironment environment = serviceProvider.GetRequiredService<IHostEnvironment>();
            IConfiguration config = serviceProvider.GetRequiredService<IConfiguration>();
            IOptions<StorageOptions> storageOptions = serviceProvider.GetRequiredService<IOptions<StorageOptions>>();
            string? configured = config["Engagement:PublicMediaRoot"];
            string root = string.IsNullOrWhiteSpace(configured)
                ? Path.Combine(environment.ContentRootPath, "public-media")
                : configured;
            return new PushMediaStore(root, storageOptions);
        });

        services.AddDbContext<EngagementDbContext>(options =>
            options
                .UseSqlServer(
                    databaseConnectionString,
                    sqlServerOptions => sqlServerOptions
                        .MigrationsHistoryTable(HistoryRepository.DefaultTableName, Schemas.Engagement)));

        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<EngagementDbContext>());
        services.AddScoped<IEngagementApi, EngagementApi>();
        services.AddScoped<IDiscountEvaluationContextResolver, DiscountEvaluationContextResolver>();
        services.AddScoped<IPromotionStatusEvaluator, PromotionStatusEvaluator>();
        services.AddScoped<DiscountRepository>();
        services.AddScoped<IDiscountRepository>(static sp => sp.GetRequiredService<DiscountRepository>());
        services.AddScoped<IDiscountAdminPersistence>(static sp => sp.GetRequiredService<DiscountRepository>());
        services.AddScoped<IDiscountReservationRepository, DiscountReservationRepository>();
        services.AddScoped<IDiscountUsageRepository, DiscountUsageRepository>();
        services.AddScoped<IBannerRepository, BannerRepository>();
        services.AddScoped<IPromotionRepository, PromotionRepository>();
        services.AddScoped<IPromotionReservationRepository, PromotionReservationRepository>();
        services.AddScoped<IPushCampaignRepository, PushCampaignRepository>();
        services.AddScoped<ICampaignMutationReceiptRepository, CampaignMutationReceiptRepository>();
    }
}
// => Migration & Update Database
//dotnet ef migrations add "Create Database" --context EngagementDbContext -o Database/Migrations  --startup-project ../../../../API/OrderPro.Api/OrderPro.Api.csproj
//dotnet ef database update --context EngagementDbContext --startup-project ../../../../API/OrderPro.Api/OrderPro.Api.csproj
