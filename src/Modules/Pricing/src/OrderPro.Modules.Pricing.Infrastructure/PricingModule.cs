using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Infrastructure.Outbox;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Versioning;
using OrderPro.Modules.Pricing.Application.Abstractions.Catalog;
using OrderPro.Modules.Pricing.Application.Abstractions.Customers;
using OrderPro.Modules.Pricing.Application.Abstractions.Data;
using OrderPro.Modules.Pricing.Application.Abstractions.FieldSales;
using OrderPro.Modules.Pricing.Application.Abstractions.Ordering;
using OrderPro.Modules.Pricing.Domain.Receipts;
using OrderPro.Modules.Pricing.Domain.VendorPrices;
using OrderPro.Modules.Pricing.Domain.VendorProducts;
using OrderPro.Modules.Pricing.Domain.Vendors;
using OrderPro.Modules.Pricing.Infrastructure.Customers;
using OrderPro.Modules.Pricing.Infrastructure.Database;
using OrderPro.Modules.Pricing.Infrastructure.FieldSales;
using OrderPro.Modules.Pricing.Infrastructure.Http;
using OrderPro.Modules.Pricing.Infrastructure.Outbox;
using OrderPro.Modules.Pricing.Infrastructure.PublicApi;
using OrderPro.Modules.Pricing.Infrastructure.Receipts;
using OrderPro.Modules.Pricing.Infrastructure.VendorPrices;
using OrderPro.Modules.Pricing.Infrastructure.VendorProducts;
using OrderPro.Modules.Pricing.Infrastructure.Vendors;
using OrderPro.Modules.Pricing.PublicApi;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Options;
using Polly;
using Polly.Hedging;
using OrderPro.BuildingBlocks.Infrastructure.Authentication;
using OrderPro.Modules.Pricing.Domain.VendorBranches;
using OrderPro.Modules.Pricing.Infrastructure.VendorBranches;

namespace OrderPro.Modules.Pricing.Infrastructure;

public static class PricingModule
{
    public static IServiceCollection AddPricingModule(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddDomainEventHandlers();
        services.AddEndpoints(Presentation.AssemblyReference.Assembly);
        services.AddApiVersioningConfiguration();
        services.AddInfrastructure(configuration);

        return services;
    }

    private static void AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        string databaseConnectionString = configuration.GetConnectionString("WriteDatabase")!;

        services.Configure<CustomersClientOptions>(configuration.GetSection(CustomersClientOptions.SectionName));
        services
            .AddHttpClient<ICustomersClient, CustomersHttpClient>("Pricing.Customers", (serviceProvider, httpClient) =>
            {
                CustomersClientOptions options = serviceProvider
                    .GetRequiredService<IOptions<CustomersClientOptions>>().Value;
                if (!Uri.TryCreate(options.BaseUrl, UriKind.Absolute, out Uri? baseAddress))
                {
                    throw new InvalidOperationException("Pricing:Customers:BaseUrl is required.");
                }

                string absolute = baseAddress.AbsoluteUri;
                if (!absolute.EndsWith('/'))
                {
                    absolute += "/";
                }

                httpClient.BaseAddress = new Uri(absolute, UriKind.Absolute);
                httpClient.Timeout = TimeSpan.FromSeconds(5);
            })
            .AddHttpMessageHandler<VisitorStoreSessionForwardingHandler>();

        services.AddDbContext<PricingDbContext>((sp, options) =>
            options
                .UseSqlServer(
                    databaseConnectionString,
                    sqlServerOptions => sqlServerOptions
                        .MigrationsHistoryTable(HistoryRepository.DefaultTableName, Schemas.Pricing))
                .AddInterceptors(sp.GetRequiredService<InsertOutboxMessagesInterceptor>()));

        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<PricingDbContext>());
        services.AddScoped<IVendorRepository, VendorRepository>();
        services.AddScoped<IVendorBranchRepository, VendorBranchRepository>();
        services.AddScoped<IVendorProductRepository, VendorProductRepository>();
        services.AddScoped<IVendorPriceRepository, VendorPriceRepository>();
        services.AddScoped<IVendorPriceHistoryRepository, VendorPriceHistoryRepository>();
        services.AddScoped<IPricingMutationReceiptRepository, PricingMutationReceiptRepository>();
        services.AddScoped<IPricingApi, PricingApi>();

        //HttpClient
        services.AddHttpContextAccessor();
        services.AddTransient<AuthTokenHandler>();

        services.AddHttpClient().ConfigureHttpClientDefaults(AddIdempotentRequestHedging);
        services.AddHttpClient<ICatalogClient, CatalogClient>("Pricing.Catalog", client =>
        {
            client.BaseAddress = new Uri(configuration["Pricing:Catalog:BaseUrl"]!);
        }).AddHttpMessageHandler<AuthTokenHandler>();
        services.AddHttpClient<ICustomerLookupClient, CustomerLookupClient>("Pricing.CustomerLookup", client =>
        {
            client.BaseAddress = new Uri(configuration["Pricing:Customers:BaseUrl"]!);
        }).AddHttpMessageHandler<AuthTokenHandler>();
        services.AddHttpClient<IStoreLookupClient, StoreLookupClient>("Pricing.StoreLookup", client =>
        {
            client.BaseAddress = new Uri(configuration["Pricing:Customers:BaseUrl"]!);
        }).AddHttpMessageHandler<AuthTokenHandler>();

        Uri fieldSalesBaseAddress = configuration.GetValue<Uri>("Pricing:FieldSales:BaseUrl")
            ?? throw new InvalidOperationException("Pricing:FieldSales:BaseUrl is required.");
        services.AddHttpClient<IVisitorSalesScopeClient, VisitorSalesScopeClient>(
            "Pricing.FieldSales.VisitorScope",
            client =>
            {
                client.BaseAddress = fieldSalesBaseAddress;
                client.Timeout = TimeSpan.FromSeconds(5);
            })
            .AddHttpMessageHandler<AuthTokenHandler>()
            .AddHttpMessageHandler<VisitorStoreSessionForwardingHandler>();

        Uri orderingBaseAddress = configuration.GetValue<Uri>("Pricing:Ordering:BaseUrl")
            ?? throw new InvalidOperationException("Pricing:Ordering:BaseUrl is required.");
        if (!orderingBaseAddress.IsAbsoluteUri)
        {
            throw new InvalidOperationException("Pricing:Ordering:BaseUrl must be an absolute URI.");
        }

        services.AddHttpClient<IOrderMethodLookupClient, OrderMethodLookupClient>(
            "Pricing.Ordering.Methods",
            client =>
            {
                string absolute = orderingBaseAddress.AbsoluteUri;
                if (!absolute.EndsWith('/'))
                {
                    absolute += "/";
                }

                client.BaseAddress = new Uri(absolute, UriKind.Absolute);
                client.Timeout = TimeSpan.FromSeconds(5);
            }).AddHttpMessageHandler<AuthTokenHandler>();

        services.Configure<OutboxOptions>(configuration.GetSection("Pricing:Outbox"));
        services.ConfigureOptions<ConfigureProcessOutboxJob>();
    }

    private static void AddDomainEventHandlers(this IServiceCollection services)
    {
        Type[] domainEventHandlers = Application.AssemblyReference.Assembly
            .GetTypes()
            .Where(static t => t is { IsClass: true, IsAbstract: false })
            .Where(t => t.IsAssignableTo(typeof(IDomainEventHandler)))
            .ToArray();

        foreach (Type domainEventHandler in domainEventHandlers)
        {
            services.TryAddScoped(domainEventHandler);

            Type domainEvent = domainEventHandler
                .GetInterfaces()
                .Single(static i =>
                    i.IsGenericType &&
                    i.GetGenericTypeDefinition() == typeof(IDomainEventHandler<>))
                .GetGenericArguments()
                .Single();

            Type closedIdempotentHandler = typeof(IdempotentDomainEventHandler<>).MakeGenericType(domainEvent);

            services.Decorate(domainEventHandler, closedIdempotentHandler);
        }
    }

    private static void AddIdempotentRequestHedging(IHttpClientBuilder builder)
    {
        builder.AddStandardHedgingHandler().Configure(static options =>
        {
            Func<HedgingPredicateArguments<HttpResponseMessage>, ValueTask<bool>> previous =
                options.Hedging.ShouldHandle;
            options.Hedging.ShouldHandle = arguments =>
            {
                HttpRequestMessage? request = arguments.Context.GetRequestMessage();
                if (request is not null
                    && request.Method != HttpMethod.Get
                    && request.Method != HttpMethod.Head)
                {
                    return ValueTask.FromResult(false);
                }

                return previous(arguments);
            };
        });
    }
}
