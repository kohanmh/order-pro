using OrderPro.Modules.SalesAi.Infrastructure.Authorization;
using OrderPro.Modules.SalesAi.Infrastructure.Briefings.Commands;
using OrderPro.Modules.SalesAi.Infrastructure.Decisions.Commands;
using OrderPro.Modules.SalesAi.Infrastructure.Offers.Commands;
using OrderPro.Modules.SalesAi.Infrastructure.Opportunities.Commands;
using OrderPro.Modules.SalesAi.Infrastructure.Policies.Commands;
using OrderPro.Modules.SalesAi.Infrastructure.Visits.Commands;
using OrderPro.Modules.SalesAi.Application.Abstractions.Catalog;
using OrderPro.Modules.SalesAi.Application.Abstractions.Customers;
using OrderPro.Modules.SalesAi.Application.Abstractions.Data;
using OrderPro.Modules.SalesAi.Application.Abstractions.Identity;
using OrderPro.Modules.SalesAi.Application.Abstractions.Marketing;
using OrderPro.Modules.SalesAi.Application.Abstractions.Notification;
using OrderPro.Modules.SalesAi.Infrastructure.Notification;
using OrderPro.Modules.SalesAi.Application.Abstractions.Ordering;
using OrderPro.Modules.SalesAi.Domain;
using OrderPro.Modules.SalesAi.Infrastructure.Database;
using OrderPro.Modules.SalesAi.Infrastructure.Http;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using OrderPro.Modules.SalesAi.Infrastructure.Database.Commands;
using OrderPro.Modules.SalesAi.Infrastructure.Database.Queries;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace OrderPro.Modules.SalesAi.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddSalesAiInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        (string readConnection, string writeConnection) = DbConnectionFactory.GetRequiredIsolatedConnectionStrings(configuration);
        services.AddKeyedScoped<IDbConnectionFactory>(typeof(SalesAiQueryModule), (_, _) => new DbConnectionFactory(readConnection));
        services.AddKeyedScoped<IDbConnectionFactory>(typeof(SalesAiWriteModule), (_, _) => new DbConnectionFactory(writeConnection));
        services.AddModuleReadPersistence<SalesAiQueryModule>(
            configuration, "SalesAi", Schemas.SalesAi, typeof(SalesAiDbContext).Assembly,
            scanRepositories: true, normalizedSearchParameters: [], enforceSchemaOwnership: true, useKeyedReadConnection: true);
        services.AddDbContext<SalesAiDbContext>((provider, options) =>
            options.UseSqlServer(writeConnection,
                sql => sql.MigrationsHistoryTable(HistoryRepository.DefaultTableName, Schemas.SalesAi))
                .AddModuleDomainOutbox<SalesAiDbContext>(provider));
        services.AddModuleCommandPersistence<SalesAiDbContext, IUnitOfWork, SalesAiUnitOfWork>();
        services.AddModuleCommandRepositories<SalesAiDbContext>();
        services.AddModuleMessaging<SalesAiWriteModule, SalesAiDbContext, IUnitOfWork>(
            new ModuleMessagingRoutes(Schemas.SalesAi), new ModuleMessagingOptions(),
            Application.AssemblyReference.Assembly, startWorkers: false);
        services.AddHttpContextAccessor();
        services.AddScoped<ISalesAiCaller, SalesAiCaller>();
        services.AddScoped<ICatalogProductClient, CatalogProductClient>();
        services.AddScoped<OrderPro.Modules.SalesAi.Application.Offers.StoreProductPurchasability>();
        services.AddScoped<ICustomerDirectoryClient, CustomerDirectoryClient>();
        services.AddScoped<IUserDirectoryClient, UserDirectoryClient>();
        services.AddScoped<ISalesCartClient, SalesCartClient>();
        services.AddScoped<IMarketingGateClient, MarketingGateClient>();
        services.AddScoped<IVisitSmsClient, VisitSmsClient>();
        return services;
    }
}
