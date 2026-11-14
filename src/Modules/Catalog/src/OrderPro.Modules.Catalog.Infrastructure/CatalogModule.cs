using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.Modules.Catalog.Application.Abstractions.Data;
using OrderPro.Modules.Catalog.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Presentation.Versioning;
using OrderPro.Modules.Catalog.Domain.Brands;
using OrderPro.Modules.Catalog.Domain.Categories;
using OrderPro.Modules.Catalog.Domain.Homepage;
using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.Modules.Catalog.Domain.Receipts;
using OrderPro.Modules.Catalog.Domain.TaxRates;
using OrderPro.Modules.Catalog.Domain.ReadModels.VendorProducts;
using OrderPro.Modules.Catalog.Domain.Wishlist;
using OrderPro.Modules.Catalog.Infrastructure.Brands;
using OrderPro.Modules.Catalog.Infrastructure.ReadModels.VendorProducts;
using OrderPro.Modules.Catalog.Infrastructure.Catalog;
using OrderPro.Modules.Catalog.Infrastructure.Categories;
using OrderPro.Modules.Catalog.Infrastructure.Homepage;
using OrderPro.Modules.Catalog.Infrastructure.Products;
using OrderPro.Modules.Catalog.Infrastructure.TaxRates;
using OrderPro.Modules.Catalog.Infrastructure.Wishlist;
using OrderPro.Modules.Catalog.Application.Abstractions.Customers;
using OrderPro.Modules.Catalog.Application.Abstractions.Identity;
using OrderPro.Modules.Catalog.Application.Abstractions.Ordering;
using OrderPro.Modules.Catalog.Application.Abstractions.Pricing;
using Microsoft.Extensions.Hosting;
using OrderPro.Modules.Catalog.Application.Abstractions.Media;
using OrderPro.Modules.Catalog.Infrastructure.Http;
using OrderPro.Modules.Catalog.Infrastructure.Media;
using OrderPro.Modules.Catalog.Infrastructure.Identity;
using OrderPro.Modules.Catalog.Infrastructure.Pricing;
using Microsoft.Extensions.Options;
using OrderPro.Modules.Catalog.Application.Abstractions.FieldSales;
using OrderPro.Modules.Catalog.Infrastructure.FieldSales;
using OrderPro.BuildingBlocks.Application.EventBus;
using Microsoft.Extensions.DependencyInjection.Extensions;
using OrderPro.Modules.Catalog.Infrastructure.Inbox;
using OrderPro.Modules.Catalog.Infrastructure.PublicApi;
using OrderPro.Modules.Catalog.PublicApi;
using MassTransit;
using OrderPro.Modules.Pricing.IntegrationEvents;

namespace OrderPro.Modules.Catalog.Infrastructure;

public static class CatalogModule
{
    public static IServiceCollection AddCatalogModule(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddIntegrationEventHandlers();
        services.AddEndpoints(Presentation.AssemblyReference.Assembly);
        services.AddApiVersioningConfiguration();
        services.AddInfrastructure(configuration);

        return services;
    }

    public static void ConfigureConsumers(IRegistrationConfigurator registrationConfigurator, string instanceId)
    {
        registrationConfigurator.AddConsumer<IntegrationEventConsumer<VendorProductCreatedIntegrationEvent>>()
            .Endpoint(c => c.InstanceId = instanceId);
        registrationConfigurator.AddConsumer<IntegrationEventConsumer<VendorProductUpdatedIntegrationEvent>>()
            .Endpoint(c => c.InstanceId = instanceId);
        registrationConfigurator.AddConsumer<IntegrationEventConsumer<VendorProductArchivedIntegrationEvent>>()
            .Endpoint(c => c.InstanceId = instanceId);
    }

    private static void AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        string databaseConnectionString = configuration.GetConnectionString("WriteDatabase")!;

        // EF Core - Write
        services.AddDbContext<CatalogDbContext>(options =>
            options
                .UseSqlServer(
                    databaseConnectionString,
                    sqlServerOptions => sqlServerOptions
                        .MigrationsHistoryTable(HistoryRepository.DefaultTableName, Schemas.Catalog)));

        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<CatalogDbContext>());

        services.AddScoped<IBrandRepository, BrandRepository>();
        services.AddScoped<ITaxRateRepository, TaxRateRepository>();
        services.AddScoped<ICategoryRepository, CategoryRepository>();
        services.AddScoped<IProductRepository, ProductRepository>();
        services.AddScoped<IProductImageRepository, ProductImageRepository>();
        services.AddScoped<IHomepageSectionRepository, HomepageSectionRepository>();
        services.AddScoped<IWishlistItemRepository, WishlistItemRepository>();
        services.AddScoped<ICatalogMutationReceiptRepository, CatalogMutationReceiptRepository>();
        services.AddScoped<IVendorProductReadModelRepository, VendorProductReadModelRepository>();
        
        services.AddScoped<ICatalogApi, CatalogApi>();

        services.Configure<InboxOptions>(configuration.GetSection("Catalog:Inbox"));
        services.ConfigureOptions<ConfigureProcessInboxJob>();

        services.Configure<CatalogIdentityOptions>(configuration.GetSection(CatalogIdentityOptions.SectionName));
        services.AddHttpClient<IUserProductAccess, IdentityProductAccessClient>(ConfigureIdentityClient);
        services.AddHttpClient<IUserDirectoryClient, UserDirectoryClient>("Catalog.Identity.Users",ConfigureIdentityClient);

        services.Configure<CatalogEngagementOptions>(configuration.GetSection(CatalogEngagementOptions.SectionName));
        services.AddHttpClient<IProductPricePreview, EngagementPricePreviewClient>((serviceProvider, client) =>
        {
            CatalogEngagementOptions options = serviceProvider.GetRequiredService<IOptions<CatalogEngagementOptions>>().Value;
            if (Uri.TryCreate(options.BaseUrl, UriKind.Absolute, out Uri? baseUrl))
            {
                client.BaseAddress = baseUrl;
            }

            client.Timeout = TimeSpan.FromSeconds(5);
            if (!string.IsNullOrWhiteSpace(options.InternalApiKey))
            {
                client.DefaultRequestHeaders.Add("X-Internal-Key", options.InternalApiKey);
            }
        });

        services.AddSingleton<ICatalogImageStore>(serviceProvider =>
        {
            IHostEnvironment environment = serviceProvider.GetRequiredService<IHostEnvironment>();
            string? configured = configuration["Catalog:PublicMediaRoot"];
            string root = string.IsNullOrWhiteSpace(configured)
                ? Path.Combine(environment.ContentRootPath, "public-media")
                : configured;
            return new CatalogImageStore(root);
        });

        services.AddHttpContextAccessor();
        services.AddTransient<AuthTokenHandler>();

        Uri fieldSalesBaseAddress = configuration.GetValue<Uri>("Catalog:FieldSales:BaseUrl")
            ?? throw new InvalidOperationException("Catalog:FieldSales:BaseUrl is required.");
        services.AddHttpClient<IVisitorSalesScopeClient, VisitorSalesScopeClient>(
            "Catalog.FieldSales.VisitorScope",
            client =>
            {
                client.BaseAddress = fieldSalesBaseAddress;
                client.Timeout = TimeSpan.FromSeconds(5);
            })
            .AddHttpMessageHandler<AuthTokenHandler>()
            .AddHttpMessageHandler<OrderPro.BuildingBlocks.Infrastructure.Authentication.VisitorStoreSessionForwardingHandler>();

        Uri customersBaseAddress = configuration.GetValue<Uri>("Catalog:Customers:BaseUrl")
            ?? throw new InvalidOperationException("Catalog:Customers:BaseUrl is required.");
        if (!customersBaseAddress.IsAbsoluteUri)
        {
            throw new InvalidOperationException("Catalog:Customers:BaseUrl must be an absolute URI.");
        }

        services.AddHttpClient<IAudienceCategoryLookupClient, AudienceCategoryLookupClient>(
            "Catalog.Customers.Categories",
            client =>
            {
                client.BaseAddress = customersBaseAddress;
                client.Timeout = TimeSpan.FromSeconds(5);
            }).AddHttpMessageHandler<AuthTokenHandler>()
              .AddHttpMessageHandler<OrderPro.BuildingBlocks.Infrastructure.Authentication.VisitorStoreSessionForwardingHandler>();

        Uri orderingBaseAddress = configuration.GetValue<Uri>("Catalog:Ordering:BaseUrl")
            ?? throw new InvalidOperationException("Catalog:Ordering:BaseUrl is required.");
        if (!orderingBaseAddress.IsAbsoluteUri)
        {
            throw new InvalidOperationException("Catalog:Ordering:BaseUrl must be an absolute URI.");
        }

        services.AddHttpClient<IOrderMethodLookupClient, OrderMethodLookupClient>(
            "Catalog.Ordering.Methods",
            client =>
            {
                client.BaseAddress = orderingBaseAddress;
                client.Timeout = TimeSpan.FromSeconds(5);
            }).AddHttpMessageHandler<AuthTokenHandler>()
              .AddHttpMessageHandler<OrderPro.BuildingBlocks.Infrastructure.Authentication.VisitorStoreSessionForwardingHandler>();

        Uri pricingBaseAddress = configuration.GetValue<Uri>("Catalog:Pricing:BaseUrl")
            ?? throw new InvalidOperationException("Catalog:Pricing:BaseUrl is required.");
        if (!pricingBaseAddress.IsAbsoluteUri)
        {
            throw new InvalidOperationException("Catalog:Pricing:BaseUrl must be an absolute URI.");
        }

        services.AddHttpClient<IVendorProductCatalogClient, VendorProductCatalogClient>(
            "Catalog.Pricing.VendorProducts",
            client =>
            {
                client.BaseAddress = pricingBaseAddress;
                client.Timeout = TimeSpan.FromSeconds(10);
            }).AddHttpMessageHandler<AuthTokenHandler>()
              .AddHttpMessageHandler<OrderPro.BuildingBlocks.Infrastructure.Authentication.VisitorStoreSessionForwardingHandler>();

        services.AddHttpClient<IVendorListPriceClient, VendorListPriceClient>(
            "Catalog.Pricing.VendorListPrices",
            client =>
            {
                client.BaseAddress = pricingBaseAddress;
                client.Timeout = TimeSpan.FromSeconds(10);
            }).AddHttpMessageHandler<AuthTokenHandler>()
              .AddHttpMessageHandler<OrderPro.BuildingBlocks.Infrastructure.Authentication.VisitorStoreSessionForwardingHandler>();
    }

    private static void ConfigureIdentityClient(IServiceProvider serviceProvider, HttpClient client)
    {
        CatalogIdentityOptions options = serviceProvider.GetRequiredService<IOptions<CatalogIdentityOptions>>().Value;
        if (Uri.TryCreate(options.BaseUrl, UriKind.Absolute, out Uri? baseUrl))
        {
            string absolute = baseUrl.AbsoluteUri;
            if (!absolute.EndsWith('/'))
            {
                absolute += "/";
            }

            client.BaseAddress = new Uri(absolute, UriKind.Absolute);
        }

        client.Timeout = TimeSpan.FromSeconds(5);
        if (!string.IsNullOrWhiteSpace(options.InternalApiKey))
        {
            client.DefaultRequestHeaders.Add("X-Internal-Key", options.InternalApiKey);
        }
    }
    private static void AddIntegrationEventHandlers(this IServiceCollection services)
    {
        Type[] integrationEventHandlers = Presentation.AssemblyReference.Assembly
            .GetTypes()
            .Where(static t => t is { IsClass: true, IsAbstract: false })
            .Where(t => t.IsAssignableTo(typeof(IIntegrationEventHandler)))
            .ToArray();

        foreach (Type integrationEventHandler in integrationEventHandlers)
        {
            services.TryAddScoped(integrationEventHandler);

            Type integrationEvent = integrationEventHandler
                .GetInterfaces()
                .Single(static i =>
                    i.IsGenericType &&
                    i.GetGenericTypeDefinition() == typeof(IIntegrationEventHandler<>))
                .GetGenericArguments()
                .Single();

            Type closedIdempotentHandler =
                typeof(IdempotentIntegrationEventHandler<>).MakeGenericType(integrationEvent);

            services.Decorate(integrationEventHandler, closedIdempotentHandler);
        }
    }
}
// => Migration & Update Database
//dotnet ef migrations add "Create Database" --context CatalogDbContext -o Database/Migrations  --startup-project ../../../../API/OrderPro.Api/OrderPro.Api.csproj
//dotnet ef database update --context CatalogDbContext --startup-project ../../../../API/OrderPro.Api/OrderPro.Api.csproj
