using OrderPro.Modules.Engagement.Application.Abstractions.Idempotency;
using OrderPro.Modules.Engagement.Infrastructure.Idempotency;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Engagement.Domain.Banners;
using OrderPro.Modules.Engagement.Domain.DiscountReservations;
using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Domain.DiscountUsages;
using OrderPro.Modules.Engagement.Domain.PromotionReservations;
using OrderPro.Modules.Engagement.Domain.Promotions;
using OrderPro.Modules.Engagement.Domain.PushCampaigns;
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
using OrderPro.Modules.Engagement.Infrastructure.Database;
using OrderPro.Modules.Engagement.Infrastructure.Discounts;
using OrderPro.Modules.Engagement.Infrastructure.Media;
using OrderPro.Modules.Engagement.Infrastructure.Promotions;
using OrderPro.Modules.Engagement.PublicApi;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using OrderPro.BuildingBlocks.Application.Storage;

namespace OrderPro.Modules.Engagement.Infrastructure;

public static class EngagementInfrastructure
{
    public static void AddEngagementInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        (string read, string databaseConnectionString) = DbConnectionFactory.GetRequiredIsolatedConnectionStrings(configuration);
        services.AddKeyedScoped<IDbConnectionFactory>(typeof(EngagementQueryModule), (_, _) => new DbConnectionFactory(read));
        services.AddModuleReadPersistence<EngagementQueryModule>(configuration, "engagement", Schemas.Engagement,
            typeof(EngagementInfrastructure).Assembly, scanRepositories: true, normalizedSearchParameters: [],
            enforceSchemaOwnership: true, useKeyedReadConnection: true);

        services.AddHttpContextAccessor();


        services.AddScoped<ICatalogClient, CatalogPublicApiClient>();

        services.AddScoped<IPricingClient, PricingPublicApiClient>();

        services.Configure<EngagementInternalOptions>(configuration.GetSection(EngagementInternalOptions.SectionName));
        services.AddScoped<ICustomersClient, CustomersDirectoryClient>();

        services.AddScoped<IMarketingIntelAudience, MarketingIntelPublicApiClient>();
        services.AddScoped<INotificationClient, NotificationPublicApiClient>();
        services.AddScoped<IOrderingClient, OrderingPublicApiClient>();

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

        services.AddDbContext<EngagementDbContext>((sp, options) =>
            options
                .UseSqlServer(
                    databaseConnectionString,
                    sqlServerOptions => sqlServerOptions
                        .MigrationsHistoryTable(HistoryRepository.DefaultTableName, Schemas.Engagement))
                .AddModuleDomainOutbox<EngagementDbContext>(sp));

        services.AddModuleCommandPersistence<EngagementDbContext, IUnitOfWork, EngagementUnitOfWork>();
        services.AddScoped<IDiscountEvaluationContextResolver, DiscountEvaluationContextResolver>();
        services.AddScoped<IPromotionStatusEvaluator, PromotionStatusEvaluator>();
        services.AddScoped<DiscountCommandRepository>();
        services.AddScoped<IDiscountCommandRepository>(static sp => sp.GetRequiredService<DiscountCommandRepository>());
        services.AddScoped<IDiscountAdminPersistence, DiscountAdminPersistence>();
        services.AddScoped<IDiscountReservationCommandRepository, DiscountReservationCommandRepository>();
        services.AddScoped<IDiscountUsageCommandRepository, DiscountUsageCommandRepository>();
        services.AddScoped<IBannerCommandRepository, BannerCommandRepository>();
        services.AddScoped<IPromotionCommandRepository, PromotionCommandRepository>();
        services.AddScoped<IPromotionReservationCommandRepository, PromotionReservationCommandRepository>();
        services.AddScoped<IPushCampaignCommandRepository, PushCampaignCommandRepository>();
        services.AddModuleBusinessIdempotency<EngagementWriteModule, EngagementDbContext, EngagementIdempotencyPolicy>();
        services.AddScoped<IEngagementMutationCommitter, EngagementMutationCommitter>();
        services.AddScoped<ICampaignReceiptRetirement, CampaignReceiptRetirement>();
        // No domain/integration event contracts are published or consumed by Engagement.
        // Notification enqueue is a synchronous PublicApi call owned by Notification.
        services.AddModuleMessaging<EngagementWriteModule, EngagementDbContext, IUnitOfWork>(
            new ModuleMessagingRoutes("engagement"), GetMessagingOptions(configuration),
            Application.AssemblyReference.Assembly, startWorkers: false);
    }

    public static ModuleMessagingOptions GetMessagingOptions(IConfiguration configuration)
    {
        IConfigurationSection messaging = configuration.GetSection("Engagement:Messaging");
        if (configuration.GetSection("Engagement:Outbox").Exists() || configuration.GetSection("Engagement:Inbox").Exists()
            || messaging.GetValue<bool>("UseConsumerOutbox") || messaging.GetValue<bool>("TransactionalOutbox:Enabled")
            || !messaging.GetValue("Unified:Enabled", true) || messaging.GetValue<bool>("Unified:ReadLegacyReceipts"))
        {
            throw new InvalidOperationException("Engagement requires Unified messaging. Migrate legacy Outbox and Inbox settings first.");
        }

        var options = new ModuleMessagingOptions();
        messaging.GetSection("Unified").Bind(options);
        return options;
    }
}
// => Migration & Update Database
//dotnet ef migrations add "Create Database" --context EngagementDbContext -o Database/Migrations  --startup-project ../../../../API/OrderPro.Api/OrderPro.Api.csproj
//dotnet ef database update --context EngagementDbContext --startup-project ../../../../API/OrderPro.Api/OrderPro.Api.csproj
