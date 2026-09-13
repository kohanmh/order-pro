using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.Modules.Pricing.Application.Abstractions.Data;
using OrderPro.Modules.Pricing.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Presentation.Versioning;
using OrderPro.Modules.Pricing.Domain.Vendors;
using OrderPro.Modules.Pricing.Infrastructure.Vendors;

namespace OrderPro.Modules.Pricing.Infrastructure;

public static class PricingModule
{
    public static IServiceCollection AddPricingModule(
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
        services.AddDbContext<PricingDbContext>(options =>
            options
                .UseSqlServer(
                    databaseConnectionString,
                    sqlServerOptions => sqlServerOptions
                        .MigrationsHistoryTable(HistoryRepository.DefaultTableName, Schemas.Pricing)));

        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<PricingDbContext>());

        services.AddScoped<IVendorRepository, VendorRepository>();
    }
}
// => Migration & Update Database
//dotnet ef migrations add "Create Database" --context PricingDbContext -o Database/Migrations  --startup-project ../../../../API/OrderPro.Api/OrderPro.Api.csproj
//dotnet ef database update --context PricingDbContext --startup-project ../../../../API/OrderPro.Api/OrderPro.Api.csproj