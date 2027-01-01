using Microsoft.EntityFrameworkCore;
using OrderPro.BuildingBlocks.Infrastructure.Data;

namespace OrderPro.Api.Extensions;

internal static class MigrationExtensions
{
    internal static void ApplyMigrations(this IApplicationBuilder app, IServiceCollection services)
    {
        foreach (Type contextType in DiscoverModuleDbContexts(services))
        {
            using IServiceScope scope = app.ApplicationServices.CreateScope();
            var context = (ModuleDbContext)scope.ServiceProvider.GetRequiredService(contextType);

            context.Database.Migrate();
        }
    }

    // Module composition registers concrete contexts with their own EF options.
    // Use those registrations rather than loading arbitrary assemblies or constructing contexts.
    internal static Type[] DiscoverModuleDbContexts(IServiceCollection services) =>
        services
            .Where(descriptor => !descriptor.IsKeyedService)
            .Select(descriptor => descriptor.ServiceType)
            .Where(type => type.IsClass && !type.IsAbstract && !type.ContainsGenericParameters
                && typeof(ModuleDbContext).IsAssignableFrom(type))
            .Distinct()
            .ToArray();
}
