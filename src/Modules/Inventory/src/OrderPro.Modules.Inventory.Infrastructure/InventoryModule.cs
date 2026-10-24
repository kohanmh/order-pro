using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.Modules.Inventory.Application.Abstractions.Data;
using OrderPro.Modules.Inventory.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Presentation.Versioning;
using OrderPro.Modules.Inventory.Domain.Documents;
using OrderPro.Modules.Inventory.Domain.Lots;
using OrderPro.Modules.Inventory.Domain.RouteReturns;
using OrderPro.Modules.Inventory.Domain.Stock;
using OrderPro.Modules.Inventory.Domain.Warehouses;
using OrderPro.Modules.Inventory.Application.Abstractions.Catalog;
using OrderPro.Modules.Inventory.Application.Abstractions.Customers;
using OrderPro.Modules.Inventory.Application.Abstractions.Identity;
using OrderPro.Modules.Inventory.Application.Abstractions.Ordering;
using OrderPro.Modules.Inventory.Application.Abstractions.Pricing;
using OrderPro.Modules.Inventory.Infrastructure.Http;
using OrderPro.Modules.Inventory.Infrastructure.Inventory;
using OrderPro.Modules.Inventory.Infrastructure.Warehouses;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Inventory.Infrastructure.Outbox;
using Microsoft.Extensions.DependencyInjection.Extensions;
using OrderPro.Modules.Inventory.Application.Transfers;
using OrderPro.BuildingBlocks.Infrastructure.Outbox;
using MassTransit;
using OrderPro.Modules.Inventory.Infrastructure.Inbox;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.Modules.Inventory.IntegrationEvents;

namespace OrderPro.Modules.Inventory.Infrastructure;

public static class InventoryModule
{
    public static IServiceCollection AddInventoryModule(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddDomainEventHandlers();
        services.AddIntegrationEventHandlers();
        services.AddEndpoints(Presentation.AssemblyReference.Assembly);
        services.AddApiVersioningConfiguration();
        services.AddInfrastructure(configuration);

        return services;
    }

    public static void ConfigureConsumers(IRegistrationConfigurator registrationConfigurator, string instanceId)
    {
        registrationConfigurator.AddConsumer<IntegrationEventConsumer<InventoryReservationRequestedIntegrationEvent>>()
            .Endpoint(c => c.InstanceId = instanceId);
        registrationConfigurator.AddConsumer<IntegrationEventConsumer<InventoryReleaseRequestedIntegrationEvent>>()
            .Endpoint(c => c.InstanceId = instanceId);
    }

    private static void AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        // EF Core - Write
        services.AddDbContext<InventoryDbContext>((sp, options) =>
            options
                .UseSqlServer(
                    configuration.GetConnectionString("WriteDatabase")!,
                    sqlServerOptions => sqlServerOptions
                        .MigrationsHistoryTable(HistoryRepository.DefaultTableName, Schemas.Inventory))
                        .AddInterceptors(sp.GetRequiredService<InsertOutboxMessagesInterceptor>())
                        );

        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<InventoryDbContext>());

        services.AddScoped<IWarehouseRepository, WarehouseRepository>();
        services.AddScoped<IStockRepository, StockRepository>();
        services.AddScoped<IStockMovementRepository, StockMovementRepository>();
        services.AddScoped<IStockReservationRepository, StockReservationRepository>();
        services.AddScoped<IStockReservationLotAllocationRepository, StockReservationLotAllocationRepository>();
        services.AddScoped<IInventoryLotRepository, InventoryLotRepository>();
        services.AddScoped<IPurchaseReceiptRepository, PurchaseReceiptRepository>();
        services.AddScoped<IStockTransferRepository, StockTransferRepository>();
        services.AddScoped<ICycleCountRepository, CycleCountRepository>();
        services.AddScoped<IInventoryOperationRepository, InventoryOperationRepository>();
        services.AddScoped<IRouteReturnReceiptRepository, RouteReturnReceiptRepository>();
        services.AddScoped<StockTransferWorkflow>();

        services.AddHttpContextAccessor();
        services.AddTransient<AuthTokenHandler>();

        Uri catalogBaseAddress = configuration.GetValue<Uri>("Inventory:Catalog:BaseUrl")
            ?? throw new InvalidOperationException("Inventory:Catalog:BaseUrl is required.");
        if (!catalogBaseAddress.IsAbsoluteUri)
        {
            throw new InvalidOperationException("Inventory:Catalog:BaseUrl must be an absolute URI.");
        }

        services.AddHttpClient<ICatalogClient, CatalogClient>("Inventory.Catalog", client =>
        {
            client.BaseAddress = catalogBaseAddress;
            client.Timeout = TimeSpan.FromSeconds(5);
        }).AddHttpMessageHandler<AuthTokenHandler>();

        Uri pricingBaseAddress = configuration.GetValue<Uri>("Inventory:Pricing:BaseUrl")
            ?? throw new InvalidOperationException("Inventory:Pricing:BaseUrl is required.");
        if (!pricingBaseAddress.IsAbsoluteUri)
        {
            throw new InvalidOperationException("Inventory:Pricing:BaseUrl must be an absolute URI.");
        }

        services.AddHttpClient<IVendorBranchLookupClient, VendorBranchLookupClient>(
            "Inventory.Pricing.VendorBranches",
            client =>
            {
                client.BaseAddress = pricingBaseAddress;
                client.Timeout = TimeSpan.FromSeconds(5);
            }).AddHttpMessageHandler<AuthTokenHandler>();

        Uri customersBaseAddress = configuration.GetValue<Uri>("Inventory:Customers:BaseUrl")
            ?? throw new InvalidOperationException("Inventory:Customers:BaseUrl is required.");
        if (!customersBaseAddress.IsAbsoluteUri)
        {
            throw new InvalidOperationException("Inventory:Customers:BaseUrl must be an absolute URI.");
        }

        services.AddHttpClient<IStoreVendorBranchClient, StoreVendorBranchClient>(
            "Inventory.Customers.StoreVendorBranches",
            client =>
            {
                client.BaseAddress = customersBaseAddress;
                client.Timeout = TimeSpan.FromSeconds(5);
            }).AddHttpMessageHandler<AuthTokenHandler>();

        Uri orderingBaseAddress = configuration.GetValue<Uri>("Inventory:Ordering:BaseUrl")
            ?? throw new InvalidOperationException("Inventory:Ordering:BaseUrl is required.");
        if (!orderingBaseAddress.IsAbsoluteUri)
        {
            throw new InvalidOperationException("Inventory:Ordering:BaseUrl must be an absolute URI.");
        }

        services.AddHttpClient<IOrderingClient, OrderingClient>(
            "Inventory.Ordering",
            client =>
            {
                client.BaseAddress = orderingBaseAddress;
                client.Timeout = TimeSpan.FromSeconds(5);
            }).AddHttpMessageHandler<AuthTokenHandler>();

        Uri identityBaseAddress = configuration.GetValue<Uri>("Inventory:Identity:BaseUrl")
            ?? orderingBaseAddress;
        services.AddHttpClient<IRuntimeSettingsClient, RuntimeSettingsClient>(
            "Inventory.Identity",
            client =>
            {
                client.BaseAddress = identityBaseAddress;
                client.Timeout = TimeSpan.FromSeconds(5);
            }).AddHttpMessageHandler<AuthTokenHandler>();

        services.Configure<OutboxOptions>(configuration.GetSection("Inventory:Outbox"));
        services.ConfigureOptions<ConfigureProcessOutboxJob>();
        services.Configure<InboxOptions>(configuration.GetSection("Inventory:Inbox"));
        services.ConfigureOptions<ConfigureProcessInboxJob>();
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
