using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Versioning;
using OrderPro.Modules.SalesAi.Application.Abstractions.Data;
using OrderPro.Modules.SalesAi.Domain;
using OrderPro.Modules.SalesAi.Infrastructure.Database;
using OrderPro.Modules.SalesAi.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace OrderPro.Modules.SalesAi.Infrastructure;

public static class SalesAiModule
{
    public static IServiceCollection AddSalesAiModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddEndpoints(Presentation.AssemblyReference.Assembly);
        services.AddApiVersioningConfiguration();
        services.AddDbContext<SalesAiDbContext>(options =>
            options.UseSqlServer(
                configuration.GetConnectionString("Database")!,
                sql => sql.MigrationsHistoryTable(HistoryRepository.DefaultTableName, Schemas.SalesAi)));
        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<SalesAiDbContext>());
        services.AddScoped<ISalesAiRepository, SalesAiRepository>();
        return services;
    }
}
// => Migration & Update Database
//dotnet ef migrations add "Create Database" --context SalesAiDbContext -o Database/Migrations  --startup-project ../../../../API/OrderPro.Api/OrderPro.Api.csproj
//dotnet ef database update --context SalesAiDbContext --startup-project ../../../../API/OrderPro.Api/OrderPro.Api.csproj