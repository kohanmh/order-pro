using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.Modules.Identity.Application.Abstractions.Data;
using OrderPro.Modules.Identity.Domain.Users;
using OrderPro.Modules.Identity.Infrastructure.Database;
using OrderPro.Modules.Identity.Infrastructure.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.Modules.Identity.Infrastructure.Identity;
using OrderPro.Modules.Identity.Application.Abstractions.Identity;
using Microsoft.Extensions.Options;
using OrderPro.BuildingBlocks.Application.Authorization;
using OrderPro.Modules.Identity.Infrastructure.Authorization;
using OrderPro.BuildingBlocks.Presentation.Versioning;
using OrderPro.Modules.Identity.Domain.Roles;
using OrderPro.Modules.Identity.Infrastructure.Roles;
using OrderPro.Modules.Identity.Domain.Permissions;
using OrderPro.Modules.Identity.Infrastructure.Permissions;

namespace OrderPro.Modules.Identity.Infrastructure;

public static class IdentityModule
{
    public static IServiceCollection AddIdentityModule(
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
        services.AddScoped<IPermissionService, PermissionService>();

        services.Configure<KeyCloakOptions>(configuration.GetSection("Identity:KeyCloak"));

        services.AddTransient<IIdentityProviderService, IdentityProviderService>();
        services.AddTransient<KeyCloakAuthDelegatingHandler>();

        //httpclient-admin
        services
            .AddHttpClient<KeyCloakClient>((serviceProvider, httpClient) =>
            {
                KeyCloakOptions keyCloakOptions = serviceProvider
                    .GetRequiredService<IOptions<KeyCloakOptions>>().Value;
                httpClient.BaseAddress = new Uri(keyCloakOptions.AdminUrl);
            })
            .AddHttpMessageHandler<KeyCloakAuthDelegatingHandler>();

        //httpclient - public
        services.AddHttpClient("KeycloakPublicClient", (serviceProvider, httpClient) =>
        {
            KeyCloakOptions options = serviceProvider.GetRequiredService<IOptions<KeyCloakOptions>>().Value;
            httpClient.BaseAddress = new Uri(options.TokenUrl);
        });

        // EF Core - Write
        services.AddDbContext<IdentityDbContext>(options =>
            options
                .UseSqlServer(
                    configuration.GetConnectionString("Database")!,
                    sqlServerOptions => sqlServerOptions
                        .MigrationsHistoryTable(HistoryRepository.DefaultTableName, Schemas.Identity)));

        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<IdentityDbContext>());

        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IRoleRepository, RoleRepository>();
        services.AddScoped<IPermissionRepository, PermissionRepository>();

        services.AddScoped<IPermissionService, PermissionService>();
    }
}
// => Migration & Update Database
//dotnet ef migrations add "Create Database" --context IdentityDbContext -o Database/Migrations  --startup-project ../../../../API/OrderPro.Api/OrderPro.Api.csproj
//dotnet ef database update --context IdentityDbContext --startup-project ../../../../API/OrderPro.Api/OrderPro.Api.csproj