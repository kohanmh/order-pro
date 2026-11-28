using Dapper;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.Modules.FieldSales.Application.Abstractions.Data;
using OrderPro.Modules.FieldSales.Application.Abstractions.Catalog;
using OrderPro.Modules.FieldSales.Application.Abstractions.Customers;
using OrderPro.Modules.FieldSales.Application.Abstractions.Identity;
using OrderPro.Modules.FieldSales.Infrastructure.Http.Catalog;
using OrderPro.Modules.FieldSales.Infrastructure.Http.Customers;
using OrderPro.Modules.FieldSales.Infrastructure.Database;
using OrderPro.Modules.FieldSales.Infrastructure.Http.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Presentation.Versioning;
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
using OrderPro.Modules.FieldSales.Infrastructure.PublicApi;
using OrderPro.Modules.FieldSales.PublicApi;

namespace OrderPro.Modules.FieldSales.Infrastructure;

public static class FieldSalesModule
{
    public static IServiceCollection AddFieldSalesModule(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        SqlMapper.AddTypeHandler(new DateOnlyTypeHandler());
        SqlMapper.AddTypeHandler(new NullableDateOnlyTypeHandler());
        services.AddEndpoints(Presentation.AssemblyReference.Assembly);
        services.AddApiVersioningConfiguration();
        services.AddInfrastructure(configuration);

        return services;
    }

    private static void AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        string databaseConnectionString = configuration.GetConnectionString("WriteDatabase")!;

        services.AddDbContext<FieldSalesDbContext>(options =>
            options
                .UseSqlServer(
                    databaseConnectionString,
                    sqlServerOptions => sqlServerOptions
                        .MigrationsHistoryTable(HistoryRepository.DefaultTableName, Schemas.FieldSales)));

        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<FieldSalesDbContext>());
        services.AddScoped<ISalesRouteRepository, SalesRouteRepository>();
        services.AddScoped<ISalesLineRepository, SalesLineRepository>();
        services.AddScoped<IVisitVerificationPolicyRepository, VisitVerificationPolicyRepository>();
        services.AddScoped<IVisitorProfileRepository, VisitorProfileRepository>();
        services.AddScoped<IVisitorLocationRepository, VisitorLocationRepository>();
        services.AddScoped<IRouteStoreRepository, RouteStoreRepository>();
        services.AddScoped<IRouteScheduleRepository, RouteScheduleRepository>();
        services.AddScoped<IScheduleExceptionRepository, ScheduleExceptionRepository>();
        services.AddScoped<IRouteVisitRepository, RouteVisitRepository>();
        services.AddScoped<IVisitActivityRepository, VisitActivityRepository>();
        services.AddScoped<IAssistedOrderRepository, AssistedOrderRepository>();
        services.AddScoped<IRoutePlanningReadPort, RoutePlanningReadPort>();
        services.AddScoped<IFieldSalesApi, FieldSalesApi>();

        services.Configure<VisitorGpsReminderOptions>(
            configuration.GetSection(VisitorGpsReminderOptions.SectionName));
        services.Configure<FieldSalesNotificationOptions>(
            configuration.GetSection(FieldSalesNotificationOptions.SectionName));
        services.ConfigureOptions<ConfigureVisitorGpsReminderJob>();
        services.AddHttpClient<IVisitorGpsReminderNotifier, VisitorGpsReminderNotifier>(
            "FieldSales.Notification.GpsReminder",
            (serviceProvider, client) =>
            {
                FieldSalesNotificationOptions options = serviceProvider
                    .GetRequiredService<IOptions<FieldSalesNotificationOptions>>()
                    .Value;
                if (!Uri.TryCreate(options.BaseUrl, UriKind.Absolute, out Uri? baseAddress))
                {
                    throw new InvalidOperationException("FieldSales:Notification:BaseUrl is required.");
                }

                client.BaseAddress = baseAddress;
                client.Timeout = TimeSpan.FromSeconds(10);
            });

        services.AddHttpClient<IUserDirectoryClient, UserDirectoryClient>(
            "FieldSales.Identity.Users",
            client =>
            {
                string? baseUrl = configuration["FieldSales:Identity:BaseUrl"];
                if (Uri.TryCreate(baseUrl, UriKind.Absolute, out Uri? uri))
                {
                    string absolute = uri.AbsoluteUri;
                    if (!absolute.EndsWith('/'))
                    {
                        absolute += "/";
                    }

                    client.BaseAddress = new Uri(absolute);
                }

                client.Timeout = TimeSpan.FromSeconds(5);
            });

        services.AddHttpClient<ICustomerStoreDirectory, CustomerStoreDirectoryClient>(
            "FieldSales.Customers",
            client =>
            {
                string? baseUrl = configuration["FieldSales:Customers:BaseUrl"];
                if (Uri.TryCreate(baseUrl, UriKind.Absolute, out Uri? uri))
                {
                    string absolute = uri.AbsoluteUri;
                    if (!absolute.EndsWith('/'))
                    {
                        absolute += "/";
                    }

                    client.BaseAddress = new Uri(absolute);
                }

                client.Timeout = TimeSpan.FromSeconds(5);
            });

        services.AddHttpClient<ICatalogProductLookupClient, CatalogProductLookupClient>(
            "FieldSales.Catalog",
            client =>
            {
                string? baseUrl = configuration["FieldSales:Catalog:BaseUrl"];
                if (Uri.TryCreate(baseUrl, UriKind.Absolute, out Uri? uri))
                {
                    string absolute = uri.AbsoluteUri;
                    if (!absolute.EndsWith('/'))
                    {
                        absolute += "/";
                    }

                    client.BaseAddress = new Uri(absolute);
                }

                client.Timeout = TimeSpan.FromSeconds(5);
            });
    }
}
// => Migration & Update Database
//dotnet ef migrations add "Create Database" --context FieldSalesDbContext -o Database/Migrations  --startup-project ../../../../API/OrderPro.Api/OrderPro.Api.csproj
//dotnet ef database update --context FieldSalesDbContext --startup-project ../../../../API/OrderPro.Api/OrderPro.Api.csproj
//dotnet ef migrations script "20261101055613_Add VisitorLocations" --context FieldSalesDbContext --startup-project ../../../../API/OrderPro.Api/OrderPro.Api.csproj -o Database/Migrations/latest_migration.sql
