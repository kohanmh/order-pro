using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Versioning;
using OrderPro.Modules.Assistant.Application.Abstractions.Customers;
using OrderPro.Modules.Assistant.Application.Abstractions.Data;
using OrderPro.Modules.Assistant.Application.Abstractions.Ordering;
using OrderPro.Modules.Assistant.Domain;
using OrderPro.Modules.Assistant.Infrastructure.Customers;
using OrderPro.Modules.Assistant.Infrastructure.Database;
using OrderPro.Modules.Assistant.Infrastructure.Ordering;
using OrderPro.Modules.Assistant.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace OrderPro.Modules.Assistant.Infrastructure;

public static class AssistantModule
{
    public static IServiceCollection AddAssistantModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddEndpoints(Presentation.AssemblyReference.Assembly);
        services.AddApiVersioningConfiguration();
        services.Configure<AssistantOrderingOptions>(configuration.GetSection(AssistantOrderingOptions.SectionName));
        services.Configure<AssistantCustomersOptions>(configuration.GetSection(AssistantCustomersOptions.SectionName));
        services.AddHttpClient<IOrderCheckout, HttpOrderCheckout>("Assistant.Ordering", (serviceProvider, httpClient) =>
        {
            AssistantOrderingOptions options = serviceProvider.GetRequiredService<IOptions<AssistantOrderingOptions>>().Value;
            if (!Uri.TryCreate(options.BaseUrl, UriKind.Absolute, out Uri? baseAddress))
            {
                throw new InvalidOperationException("Assistant:Ordering:BaseUrl is required.");
            }

            string absolute = baseAddress.AbsoluteUri;
            if (!absolute.EndsWith('/'))
            {
                absolute += "/";
            }

            httpClient.BaseAddress = new Uri(absolute, UriKind.Absolute);
            httpClient.Timeout = TimeSpan.FromSeconds(30);
        });
        services.AddHttpClient<ICustomerStoreAccess, HttpCustomerStoreAccess>("Assistant.Customers", (serviceProvider, httpClient) =>
        {
            AssistantCustomersOptions options = serviceProvider.GetRequiredService<IOptions<AssistantCustomersOptions>>().Value;
            if (!Uri.TryCreate(options.BaseUrl, UriKind.Absolute, out Uri? baseAddress))
            {
                throw new InvalidOperationException("Assistant:Customers:BaseUrl is required.");
            }

            string absolute = baseAddress.AbsoluteUri;
            if (!absolute.EndsWith('/'))
            {
                absolute += "/";
            }

            httpClient.BaseAddress = new Uri(absolute, UriKind.Absolute);
            httpClient.Timeout = TimeSpan.FromSeconds(10);
        });
        services.AddDbContext<AssistantDbContext>(options =>
            options.UseSqlServer(
                configuration.GetConnectionString("Database")!,
                sql => sql.MigrationsHistoryTable(HistoryRepository.DefaultTableName, Schemas.Assistant)));
        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<AssistantDbContext>());
        services.AddScoped<IAssistantRepository, AssistantRepository>();
        return services;
    }
}
// => Migration & Update Database
//dotnet ef migrations add "Create Database" --context AssistantDbContext -o Database/Migrations  --startup-project ../../../../API/OrderPro.Api/OrderPro.Api.csproj
//dotnet ef database update --context AssistantDbContext --startup-project ../../../../API/OrderPro.Api/OrderPro.Api.csproj