using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;

using OrderPro.Modules.Pricing.Domain.VendorBranches;
using OrderPro.Modules.Pricing.Domain.VendorPriceHistories;
using OrderPro.Modules.Pricing.Domain.VendorPrices;
using OrderPro.Modules.Pricing.Domain.VendorProducts;
using OrderPro.Modules.Pricing.Domain.Vendors;
using System.Reflection;
using MassTransit;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using OrderPro.Modules.Pricing.Domain.VendorProducts.Events;
using OrderPro.Modules.Pricing.IntegrationEvents;
using OrderPro.Modules.Pricing.Application.VendorProducts.Commands.CreateVendorProduct;
using OrderPro.Modules.Pricing.Application.VendorProducts.Commands.UpdateVendorProduct;
using OrderPro.Modules.Pricing.Application.VendorProducts.Commands.ArchiveVendorProduct;
using OrderPro.Modules.Pricing.Application.Abstractions.Data;
using OrderPro.Modules.Pricing.Application.Abstractions.Idempotency;
using OrderPro.Modules.Pricing.Infrastructure.Database;
using OrderPro.Modules.Pricing.Infrastructure.Database.Commands;
using OrderPro.Modules.Pricing.Infrastructure.Identity;
using OrderPro.Modules.Pricing.Application.Abstractions.Identity;

using OrderPro.Modules.Pricing.Infrastructure.VendorPrices;
using OrderPro.Modules.Pricing.Infrastructure.VendorProducts;
using OrderPro.Modules.Pricing.Infrastructure.Vendors;
using OrderPro.Modules.Pricing.PublicApi;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.Modules.Pricing.Infrastructure.VendorBranches;

namespace OrderPro.Modules.Pricing.Infrastructure;

public static class PricingInfrastructure
{
    public static void AddPricingInfrastructure(this IServiceCollection services, IConfiguration configuration, Assembly handlers)
    {
        (string readConnectionString, string databaseConnectionString) = DbConnectionFactory.GetRequiredIsolatedConnectionStrings(configuration);

        services.AddKeyedScoped<IDbConnectionFactory>(typeof(PricingQueryModule), (_, _) => new DbConnectionFactory(readConnectionString));
        services.AddKeyedScoped<IDbConnectionFactory>(typeof(PricingWriteModule), (_, _) => new DbConnectionFactory(databaseConnectionString));
        services.AddModuleReadPersistence<PricingQueryModule>(configuration, "pricing", Schemas.Pricing,
            typeof(PricingInfrastructure).Assembly, scanRepositories: true, normalizedSearchParameters: [], enforceSchemaOwnership: true, useKeyedReadConnection: true);


        services.AddDbContext<PricingDbContext>((sp, options) =>
        {
            options.UseSqlServer(databaseConnectionString,
                sql => sql.MigrationsHistoryTable(HistoryRepository.DefaultTableName, Schemas.Pricing));
            options.AddModuleDomainOutbox<PricingDbContext>(sp);
        });

        services.AddModuleCommandPersistence<PricingDbContext, IUnitOfWork, PricingUnitOfWork>();
        services.AddScoped<IVendorCommandRepository, VendorRepository>();
        services.AddScoped<IVendorBranchCommandRepository, VendorBranchRepository>();
        services.AddScoped<
            OrderPro.Modules.Pricing.Application.VendorBranches.Commands.SaveBranchCoverage.IBranchCoverageWriter,
            BranchCoverageWriter>();
        services.AddScoped<IVendorProductCommandRepository, VendorProductRepository>();
        services.AddScoped<IVendorPriceCommandRepository, VendorPriceRepository>();
        services.AddScoped<IVendorPriceHistoryCommandRepository, VendorPriceHistoryRepository>();
        services.AddModuleBusinessIdempotency<PricingWriteModule, PricingDbContext, PricingIdempotencyPolicy>();
        services.AddScoped<IPricingCaller, PricingCaller>();

        services.AddHttpContextAccessor();

        services.AddScoped<VendorProductCreatedDomainEventHandler>();
        services.AddScoped<VendorProductUpdatedDomainEventHandler>();
        services.AddScoped<VendorProductArchivedDomainEventHandler>();
        var routes = new ModuleMessagingRoutes("pricing");
        routes.AddDomainHandler<VendorProductCreatedDomainEvent, VendorProductCreatedDomainEventHandler>();
        routes.AddDomainHandler<VendorProductUpdatedDomainEvent, VendorProductUpdatedDomainEventHandler>();
        routes.AddDomainHandler<VendorProductArchivedDomainEvent, VendorProductArchivedDomainEventHandler>();
        routes.AddOutgoing<VendorProductCreatedIntegrationEvent>();
        routes.AddOutgoing<VendorProductUpdatedIntegrationEvent>();
        routes.AddOutgoing<VendorProductArchivedIntegrationEvent>();
        services.AddModuleMessaging<PricingWriteModule, PricingDbContext, IUnitOfWork>(
            routes, GetPricingMessagingOptions(configuration), handlers);
    }

    public static ModuleMessagingOptions GetPricingMessagingOptions(IConfiguration configuration)
    {
        IConfigurationSection messaging = configuration.GetSection("Pricing:Messaging");
        if (messaging.GetValue<bool>("UseConsumerOutbox") || messaging.GetValue<bool>("TransactionalOutbox:Enabled")
            || !messaging.GetValue("Unified:Enabled", true) || messaging.GetValue<bool>("Unified:ReadLegacyReceipts"))
        {
            throw new InvalidOperationException("Pricing requires Unified messaging.");
        }

        IConfigurationSection unified = messaging.GetSection("Unified");
        IConfigurationSection legacy = configuration.GetSection("Pricing:Outbox");
        if ((legacy["BatchSize"] is not null && unified["Delivery:BatchSize"] is null)
            || (legacy["IntervalInSeconds"] is not null && unified["Delivery:PollMilliseconds"] is null))
        {
            throw new InvalidOperationException("Migrate Pricing:Outbox settings to Pricing:Messaging:Unified:Delivery.");
        }

        var options = new ModuleMessagingOptions { Delivery = new() { BatchSize = 50, PollMilliseconds = 5_000 } };
        unified.Bind(options);
        return options;
    }

    public static void ConfigureConsumers(IRegistrationConfigurator registration, ModuleMessagingOptions options) =>
        registration.AddModuleEnvelopeConsumer<PricingDbContext, IUnitOfWork>("pricing", options);
}
