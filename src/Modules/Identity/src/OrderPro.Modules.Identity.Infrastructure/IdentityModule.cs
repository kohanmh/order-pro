using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.Modules.Identity.Application.Abstractions.Data;
using OrderPro.Modules.Identity.Domain.Devices;
using OrderPro.Modules.Identity.Domain.Users;
using OrderPro.Modules.Identity.Infrastructure.Database;
using OrderPro.Modules.Identity.Infrastructure.Devices;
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
using OrderPro.Modules.Identity.Infrastructure.Outbox;
using OrderPro.BuildingBlocks.Application.Messaging;
using Microsoft.Extensions.DependencyInjection.Extensions;
using OrderPro.BuildingBlocks.Infrastructure.Outbox;

namespace OrderPro.Modules.Identity.Infrastructure;

public static class IdentityModule
{
    public static IServiceCollection AddIdentityModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDomainEventHandlers();
        services.AddEndpoints(Presentation.AssemblyReference.Assembly);
        services.AddApiVersioningConfiguration();
        services.AddInfrastructure(configuration);

        return services;
    }

    private static void AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<KeyCloakOptions>(configuration.GetSection("Identity:KeyCloak"));

        services.AddTransient<IIdentityProviderService, IdentityProviderService>();
        services.AddTransient<KeyCloakAuthDelegatingHandler>();

        //httpclient-admin
        services.AddHttpClient<KeyCloakClient>((serviceProvider, httpClient) =>
        {
            KeyCloakOptions keyCloakOptions = serviceProvider.GetRequiredService<IOptions<KeyCloakOptions>>().Value;
            httpClient.BaseAddress = new Uri(keyCloakOptions.AdminUrl);
        }).AddHttpMessageHandler<KeyCloakAuthDelegatingHandler>();

        //httpclient - public
        services.AddHttpClient("KeycloakPublicClient", (serviceProvider, httpClient) =>
        {
            KeyCloakOptions options = serviceProvider.GetRequiredService<IOptions<KeyCloakOptions>>().Value;
            httpClient.BaseAddress = new Uri(options.TokenUrl);
        });
        // EF Core - Write
        services.AddDbContext<IdentityDbContext>((sp, options) =>
            options
                .UseSqlServer(
                    configuration.GetConnectionString("Database")!,
                    sqlServerOptions => sqlServerOptions
                        .MigrationsHistoryTable(HistoryRepository.DefaultTableName, Schemas.Identity))
                        .AddInterceptors(sp.GetRequiredService<InsertOutboxMessagesInterceptor>()));

        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<IdentityDbContext>());

        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IDeviceRepository, DeviceRepository>();
        services.AddScoped<IRoleRepository, RoleRepository>();
        services.AddScoped<IPermissionRepository, PermissionRepository>();

        services.AddScoped<IPermissionService, PermissionService>();

        services.Configure<OutboxOptions>(configuration.GetSection("Identity:Outbox"));
        services.ConfigureOptions<ConfigureProcessOutboxJob>();
    }

    private static void AddDomainEventHandlers(this IServiceCollection services)
    {
        Type[] domainEventHandlers = Application.AssemblyReference.Assembly
            .GetTypes()
            .Where(t => t.IsAssignableTo(typeof(IDomainEventHandler)))
            .ToArray();

        foreach (Type domainEventHandler in domainEventHandlers)
        {
            services.TryAddScoped(domainEventHandler);

            Type domainEvent = domainEventHandler
                .GetInterfaces()
                .Single(i => i.IsGenericType)
                .GetGenericArguments()
                .Single();

            Type closedIdempotentHandler = typeof(IdempotentDomainEventHandler<>).MakeGenericType(domainEvent);

            services.Decorate(domainEventHandler, closedIdempotentHandler);
        }
    }
}
// => Migration & Update Database
//dotnet ef migrations add "Create Database" --context IdentityDbContext -o Database/Migrations  --startup-project ../../../../API/OrderPro.Api/OrderPro.Api.csproj
//dotnet ef database update --context IdentityDbContext --startup-project ../../../../API/OrderPro.Api/OrderPro.Api.csproj