using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.Modules.Engagement.Application.Abstractions.Data;
using OrderPro.Modules.Engagement.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Presentation.Versioning;
using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Infrastructure.Discounts;

namespace OrderPro.Modules.Engagement.Infrastructure;

public static class EngagementModule
{
    public static IServiceCollection AddEngagementModule(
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
        services.AddDbContext<EngagementDbContext>(options =>
            options
                .UseSqlServer(
                    databaseConnectionString,
                    sqlServerOptions => sqlServerOptions
                        .MigrationsHistoryTable(HistoryRepository.DefaultTableName, Schemas.Engagement)));

        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<EngagementDbContext>());

        services.AddScoped<IDiscountRepository, DiscountRepository>();
    }
}
// => Migration & Update Database
//dotnet ef migrations add "Create Database" --context EngagementDbContext -o Database/Migrations  --startup-project ../../../../API/OrderPro.Api/OrderPro.Api.csproj
//dotnet ef database update --context EngagementDbContext --startup-project ../../../../API/OrderPro.Api/OrderPro.Api.csproj