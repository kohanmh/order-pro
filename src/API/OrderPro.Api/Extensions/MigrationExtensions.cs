using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Assistant.Infrastructure.Database;
using OrderPro.Modules.Catalog.Infrastructure.Database;
using OrderPro.Modules.Customers.Infrastructure.Database;
using OrderPro.Modules.Engagement.Infrastructure.Database;
using OrderPro.Modules.Identity.Infrastructure.Database;

namespace OrderPro.Api.Extensions;

internal static class MigrationExtensions
{
    internal static void ApplyMigrations(this IApplicationBuilder app)
    {
        using IServiceScope scope = app.ApplicationServices.CreateScope();

        ApplyMigration<IdentityDbContext>(scope);
        ApplyMigration<AssistantDbContext>(scope);
        ApplyMigration<CatalogDbContext>(scope);
        ApplyMigration<EngagementDbContext>(scope);
    }

    internal static async Task ApplyCustomersMigrationsAsync(this IApplicationBuilder app, CancellationToken cancellationToken)
    {
        await using AsyncServiceScope scope = app.ApplicationServices.CreateAsyncScope();
        CustomersDbContext context = scope.ServiceProvider.GetRequiredService<CustomersDbContext>();
        await context.Database.MigrateAsync(cancellationToken);
    }

    internal static async Task VerifyCustomersSchemaAsync(this IApplicationBuilder app, CancellationToken cancellationToken)
    {
        await using AsyncServiceScope scope = app.ApplicationServices.CreateAsyncScope();
        CustomersDbContext context = scope.ServiceProvider.GetRequiredService<CustomersDbContext>();
        IEnumerable<string> applied;
        try
        {
            applied = await context.Database.GetAppliedMigrationsAsync(cancellationToken);
        }
        catch (DbException)
        {
            throw new InvalidOperationException("Customers migration history could not be read using WriteDatabase.");
        }

        if (!context.Database.GetMigrations().ToHashSet(StringComparer.Ordinal).SetEquals(applied))
        {
            throw new InvalidOperationException("Customers migration history does not match this application version. Apply the reviewed Customers migrations separately before starting the API.");
        }
    }

    private static void ApplyMigration<TDbContext>(IServiceScope scope)
        where TDbContext : DbContext
    {
        using TDbContext context = scope.ServiceProvider.GetRequiredService<TDbContext>();

        context.Database.Migrate();
    }
}
