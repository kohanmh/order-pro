using OrderPro.Modules.FieldSales.Infrastructure.Identity;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.FieldSales.Application.Abstractions.Data;
using OrderPro.Modules.FieldSales.Application.Abstractions.Catalog;
using OrderPro.Modules.FieldSales.Application.Abstractions.Customers;
using OrderPro.Modules.FieldSales.Application.Abstractions.Identity;
using OrderPro.Modules.FieldSales.Infrastructure.Catalog;
using OrderPro.Modules.FieldSales.Infrastructure.Customers;
using OrderPro.Modules.FieldSales.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.Modules.FieldSales.Application.Abstractions.Planning;
using OrderPro.Modules.FieldSales.Domain.SalesLines;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;
using OrderPro.Modules.FieldSales.Domain.Verification;
using OrderPro.Modules.FieldSales.Domain.Visitors;
using OrderPro.Modules.FieldSales.Infrastructure.FieldSales;
using OrderPro.Modules.FieldSales.Infrastructure.SalesRoutes;
using Microsoft.Extensions.Options;
using OrderPro.Modules.FieldSales.Application.Abstractions.Notifications;
using OrderPro.Modules.FieldSales.Infrastructure.Notifications;

namespace OrderPro.Modules.FieldSales.Infrastructure;

public static class FieldSalesInfrastructure
{
    public static void AddFieldSalesInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        DapperDateOnlyMapping.Register();
        (string read, string databaseConnectionString) = DbConnectionFactory.GetRequiredIsolatedConnectionStrings(configuration);
        services.AddKeyedScoped<IDbConnectionFactory>(typeof(FieldSalesQueryModule), (_, _) => new DbConnectionFactory(read));
        services.AddModuleReadPersistence<FieldSalesQueryModule>(configuration, "fieldsales", Schemas.FieldSales,
            typeof(FieldSalesInfrastructure).Assembly, scanRepositories: true, normalizedSearchParameters: [],
            enforceSchemaOwnership: true, useKeyedReadConnection: true);

        services.AddDbContext<FieldSalesDbContext>((sp, options) =>
            options
                .UseSqlServer(
                    databaseConnectionString,
                    sqlServerOptions => sqlServerOptions
                        .MigrationsHistoryTable(HistoryRepository.DefaultTableName, Schemas.FieldSales))
                .AddModuleDomainOutbox<FieldSalesDbContext>(sp));

        services.AddModuleCommandPersistence<FieldSalesDbContext, IUnitOfWork, FieldSalesUnitOfWork>();
        services.AddScoped<IFieldSalesTransactionExecutor, FieldSalesTransactionExecutor>();
        services.AddScoped<ISalesRouteCommandRepository, SalesRouteCommandRepository>();
        services.AddScoped<ISalesLineCommandRepository, SalesLineCommandRepository>();
        services.AddScoped<IVisitVerificationPolicyCommandRepository, VisitVerificationPolicyCommandRepository>();
        services.AddScoped<IVisitorProfileCommandRepository, VisitorProfileCommandRepository>();
        services.AddScoped<IVisitorLocationCommandRepository, VisitorLocationCommandRepository>();
        services.AddScoped<IRouteStoreCommandRepository, RouteStoreCommandRepository>();
        services.AddScoped<IRouteScheduleCommandRepository, RouteScheduleCommandRepository>();
        services.AddScoped<IScheduleExceptionCommandRepository, ScheduleExceptionCommandRepository>();
        services.AddScoped<IRouteVisitCommandRepository, RouteVisitCommandRepository>();
        services.AddScoped<IVisitActivityCommandRepository, VisitActivityCommandRepository>();
        services.AddScoped<IAssistedOrderCommandRepository, AssistedOrderCommandRepository>();
        services.AddScoped<IRoutePlanningReadPort, RoutePlanningReadPort>();
        services.AddModuleMessaging<FieldSalesWriteModule, FieldSalesDbContext, IUnitOfWork>(
            new ModuleMessagingRoutes("fieldsales"), new ModuleMessagingOptions(),
            Application.AssemblyReference.Assembly, startWorkers: false);

        services.Configure<VisitorGpsReminderOptions>(
            configuration.GetSection(VisitorGpsReminderOptions.SectionName));
        services.Configure<FieldSalesNotificationOptions>(
            configuration.GetSection(FieldSalesNotificationOptions.SectionName));
        services.ConfigureOptions<ConfigureVisitorGpsReminderJob>();
        services.AddScoped<IVisitorGpsReminderNotifier, VisitorGpsReminderNotifier>();

        services.AddScoped<IUserDirectoryClient, UserDirectoryClient>();

        services.AddScoped<ICustomerStoreDirectory, CustomerStoreDirectoryClient>();

        services.AddHttpContextAccessor();
        services.AddScoped<IFieldSalesVisitorCaller, FieldSalesVisitorCaller>();
        services.AddScoped<ICatalogProductLookupClient, CatalogProductLookupClient>();
    }
}
// => Migration & Update Database
//dotnet ef migrations add "Create Database" --context FieldSalesDbContext -o Database/Migrations  --startup-project ../../../../API/OrderPro.Api/OrderPro.Api.csproj
//dotnet ef database update --context FieldSalesDbContext --startup-project ../../../../API/OrderPro.Api/OrderPro.Api.csproj
//dotnet ef migrations script "20261101055613_Add VisitorLocations" --context FieldSalesDbContext --startup-project ../../../../API/OrderPro.Api/OrderPro.Api.csproj -o Database/Migrations/latest_migration.sql
