using Microsoft.Data.SqlClient;
using OrderPro.BuildingBlocks.Application.Data;
using System.Reflection;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Catalog.Domain.Brands;
using OrderPro.Modules.Catalog.Domain.Categories;
using OrderPro.Modules.Catalog.Domain.HomepageSections;
using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.Modules.Catalog.Domain.Products.ProductImages;
using OrderPro.Modules.Catalog.Domain.ProductStockAlerts;
using OrderPro.Modules.Catalog.Domain.TaxRates;
using OrderPro.Modules.Catalog.Domain.VendorProductReadModels;
using OrderPro.Modules.Catalog.Domain.WishlistItems;
using OrderPro.Modules.Catalog.Application.Abstractions.Data;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;
using OrderPro.Modules.Catalog.Infrastructure.Database;
using OrderPro.Modules.Catalog.Infrastructure.Database.Commands;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.Modules.Catalog.Infrastructure.Brands;
using OrderPro.Modules.Catalog.Infrastructure.ReadModels.VendorProducts;
using OrderPro.Modules.Catalog.Infrastructure.Categories;
using OrderPro.Modules.Catalog.Infrastructure.Homepage;
using OrderPro.Modules.Catalog.Infrastructure.Products;
using OrderPro.Modules.Catalog.Infrastructure.ProductStockAlerts;
using OrderPro.Modules.Catalog.Infrastructure.TaxRates;
using OrderPro.Modules.Catalog.Infrastructure.Wishlist;
using OrderPro.Modules.Catalog.Application.Abstractions.Identity;
using OrderPro.Modules.Catalog.Application.Abstractions.Pricing;
using Microsoft.Extensions.Hosting;
using OrderPro.Modules.Catalog.Application.Abstractions.Media;
using OrderPro.Modules.Catalog.Infrastructure.Media;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using OrderPro.BuildingBlocks.Application.EventBus;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MassTransit;
using OrderPro.Modules.Pricing.IntegrationEvents;
using OrderPro.Modules.Catalog.Infrastructure.Identity;
using OrderPro.Modules.Catalog.Infrastructure.Integrations.Engagement;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

namespace OrderPro.Modules.Catalog.Infrastructure;

public static class CatalogInfrastructure
{
    public static void ConfigureConsumers(IRegistrationConfigurator registrationConfigurator, string instanceId,
        ModuleMessagingOptions options)
    {
        registrationConfigurator.AddModuleEnvelopeConsumer<CatalogDbContext, IUnitOfWork>("catalog", options);
        registrationConfigurator.AddModuleContractConsumer<CatalogDbContext, IUnitOfWork, VendorProductCreatedIntegrationEvent>(
            "vendor-product-created-integration-event", instanceId);
        registrationConfigurator.AddModuleContractConsumer<CatalogDbContext, IUnitOfWork, VendorProductUpdatedIntegrationEvent>(
            "vendor-product-updated-integration-event", instanceId);
        registrationConfigurator.AddModuleContractConsumer<CatalogDbContext, IUnitOfWork, VendorProductArchivedIntegrationEvent>(
            "vendor-product-archived-integration-event", instanceId);
    }

    public static void AddCatalogInfrastructure(this IServiceCollection services, IConfiguration configuration, Assembly handlers)
    {
        (string readConnectionString, string writeConnectionString) =
            DbConnectionFactory.GetRequiredIsolatedConnectionStrings(configuration);
        var readSettings = new SqlConnectionStringBuilder(readConnectionString);
        var writeSettings = new SqlConnectionStringBuilder(writeConnectionString);
        if (!writeSettings.IntegratedSecurity
            && string.Equals(readSettings.UserID.Trim(), writeSettings.UserID.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Catalog ReadDatabase and WriteDatabase must use different SQL logins.");
        }

        services.AddKeyedScoped<IDbConnectionFactory>(typeof(CatalogQueryModule),
            (_, _) => new DbConnectionFactory(readConnectionString));
        services.AddKeyedScoped<IDbConnectionFactory>(typeof(CatalogWriteModule),
            (_, _) => new DbConnectionFactory(writeConnectionString));

        services.AddModuleReadPersistence<CatalogQueryModule>(configuration, "catalog", Schemas.Catalog,
            typeof(CatalogInfrastructure).Assembly, scanRepositories: true, normalizedSearchParameters: [], enforceSchemaOwnership: true, useKeyedReadConnection: true);

        // EF Core - Write
        services.AddDbContext<CatalogDbContext>((provider, options) =>
        {
            options
                .UseSqlServer(
                    writeConnectionString,
                    sqlServerOptions => sqlServerOptions
                        .MigrationsHistoryTable(HistoryRepository.DefaultTableName, Schemas.Catalog));
            options.AddModuleDomainOutbox<CatalogDbContext>(provider);
        });

        services.AddModuleCommandPersistence<CatalogDbContext, IUnitOfWork, CatalogUnitOfWork>();

        services.AddScoped<IBrandCommandRepository, BrandRepository>();
        services.AddScoped<ITaxRateCommandRepository, TaxRateRepository>();
        services.AddScoped<ICategoryCommandRepository, CategoryRepository>();
        services.AddScoped<IProductCommandRepository, ProductRepository>();
        services.AddScoped<IProductImageCommandRepository, ProductImageRepository>();
        services.AddScoped<IHomepageSectionCommandRepository, HomepageSectionRepository>();
        services.AddScoped<IWishlistItemCommandRepository, WishlistItemRepository>();
        services.AddScoped<IProductStockAlertCommandRepository, ProductStockAlertRepository>();
        services.AddHttpContextAccessor();
        services.AddScoped<ICatalogStorefrontCaller, CatalogStorefrontCaller>();
        services.AddScoped<ICatalogMutationActor, CatalogMutationActor>();
        services.AddModuleBusinessIdempotency<CatalogWriteModule, CatalogDbContext, CatalogIdempotencyPolicy>();
        services.AddScoped<IVendorProductReadModelRepository, VendorProductReadModelRepository>();

        services.AddScoped<IStorefrontProductPricing, StorefrontProductPricing>();

        AddMessaging(services, configuration, handlers);

        services.AddScoped<IUserProductAccess, RequestCachedUserProductAccess>();

        services.AddScoped<IProductPricePreview, InProcessEngagementPricePreview>();

        services.AddSingleton<ICatalogImageStore>(serviceProvider =>
        {
            IHostEnvironment environment = serviceProvider.GetRequiredService<IHostEnvironment>();
            string? configured = configuration["Catalog:PublicMediaRoot"];
            string root = string.IsNullOrWhiteSpace(configured)
                ? Path.Combine(environment.ContentRootPath, "public-media")
                : configured;
            return new CatalogImageStore(root);
        });

    }

    public static ModuleMessagingOptions GetCatalogMessagingOptions(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        IConfigurationSection messaging = configuration.GetSection("Catalog:Messaging");
        if (messaging.GetValue<bool>("UseConsumerOutbox") || messaging.GetValue<bool>("TransactionalOutbox:Enabled")
            || !messaging.GetValue("Unified:Enabled", true) || messaging.GetValue<bool>("Unified:ReadLegacyReceipts"))
        {
            throw new InvalidOperationException("Catalog requires Unified messaging. Retired messaging modes and legacy receipt reads cannot be enabled.");
        }

        IConfigurationSection unified = messaging.GetSection("Unified");
        // Legacy keys must be explicitly migrated; preserve existing no-key operational defaults.
        IConfigurationSection legacyInbox = configuration.GetSection("Catalog:Inbox");
        if ((legacyInbox["BatchSize"] is not null && unified["Delivery:BatchSize"] is null)
            || (legacyInbox["IntervalInSeconds"] is not null && unified["Delivery:PollMilliseconds"] is null))
        {
            throw new InvalidOperationException("Move Catalog:Inbox settings to Catalog:Messaging:Unified:Delivery before startup.");
        }

        var options = new ModuleMessagingOptions
        {
            Delivery = new() { BatchSize = 50, PollMilliseconds = 5_000 }
        };
        unified.Bind(options);
        return options;
    }

    private static void AddMessaging(IServiceCollection services, IConfiguration configuration, Assembly handlers)
    {
        foreach (Type handler in handlers.GetTypes().Where(type => !type.IsAbstract
            && type.IsAssignableTo(typeof(IIntegrationEventHandler))))
        {
            services.TryAddScoped(handler);
        }

        var routes = new ModuleMessagingRoutes("catalog", preserveLegacyTypedInbox: true);
        routes.AddInboxHandler<VendorProductCreatedIntegrationEvent>(handlers, "pricing", "catalog.vendor-product-created");
        routes.AddInboxHandler<VendorProductUpdatedIntegrationEvent>(handlers, "pricing", "catalog.vendor-product-updated");
        routes.AddInboxHandler<VendorProductArchivedIntegrationEvent>(handlers, "pricing", "catalog.vendor-product-archived");

        services.AddModuleMessaging<CatalogWriteModule, CatalogDbContext, IUnitOfWork>(
            routes, GetCatalogMessagingOptions(configuration), handlers);
    }
}
// => Migration & Update Database
//dotnet ef migrations add "Create Database" --context CatalogDbContext -o Database/Migrations  --startup-project ../../../../API/OrderPro.Api/OrderPro.Api.csproj
//dotnet ef database update --context CatalogDbContext --startup-project ../../../../API/OrderPro.Api/OrderPro.Api.csproj
