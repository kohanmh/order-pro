using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.Modules.Catalog.Application.Abstractions.Data;
using OrderPro.Modules.Catalog.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Presentation.Versioning;
using OrderPro.Modules.Catalog.Domain.Brands;
using OrderPro.Modules.Catalog.Domain.Receipts;
using OrderPro.Modules.Catalog.Infrastructure.Brands;
using OrderPro.Modules.Catalog.Infrastructure.Catalog;

namespace OrderPro.Modules.Catalog.Infrastructure;

public static class CatalogModule
{
    public static IServiceCollection AddCatalogModule(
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
        string databaseConnectionString = configuration.GetConnectionString("Database")!;

        // EF Core - Write
        services.AddDbContext<CatalogDbContext>(options =>
            options
                .UseSqlServer(
                    databaseConnectionString,
                    sqlServerOptions => sqlServerOptions
                        .MigrationsHistoryTable(HistoryRepository.DefaultTableName, Schemas.Catalog)));

        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<CatalogDbContext>());

        services.AddScoped<IBrandRepository, BrandRepository>();
        services.AddScoped<ICatalogMutationReceiptRepository, CatalogMutationReceiptRepository>();
    }
}
// => Migration & Update Database
//dotnet ef migrations add "Create Database" --context CatalogDbContext -o Database/Migrations  --startup-project ../../../../API/OrderPro.Api/OrderPro.Api.csproj
//dotnet ef database update --context CatalogDbContext --startup-project ../../../../API/OrderPro.Api/OrderPro.Api.csproj