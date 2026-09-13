using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.Modules.Finance.Application.Abstractions.Data;
using OrderPro.Modules.Finance.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Presentation.Versioning;
using OrderPro.Modules.Finance.Domain.Invoices;
using OrderPro.Modules.Finance.Infrastructure.Invoices;

namespace OrderPro.Modules.Finance.Infrastructure;

public static class FinanceModule
{
    public static IServiceCollection AddFinanceModule(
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
        services.AddDbContext<FinanceDbContext>(options =>
            options
                .UseSqlServer(
                    databaseConnectionString,
                    sqlServerOptions => sqlServerOptions
                        .MigrationsHistoryTable(HistoryRepository.DefaultTableName, Schemas.Finance)));

        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<FinanceDbContext>());

        services.AddScoped<IInvoiceRepository, InvoiceRepository>();
    }
}
// => Migration & Update Database
//dotnet ef migrations add "Create Database" --context FinanceDbContext -o Database/Migrations  --startup-project ../../../../API/OrderPro.Api/OrderPro.Api.csproj
//dotnet ef database update --context FinanceDbContext --startup-project ../../../../API/OrderPro.Api/OrderPro.Api.csproj