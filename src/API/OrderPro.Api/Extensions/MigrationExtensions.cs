using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Assistant.Infrastructure.Database;
using OrderPro.Modules.Catalog.Infrastructure.Database;
using OrderPro.Modules.Customers.Infrastructure.Database;
using OrderPro.Modules.Engagement.Infrastructure.Database;
using OrderPro.Modules.Identity.Infrastructure.Database;
using OrderPro.Modules.Inventory.Infrastructure.Database;
using OrderPro.Modules.Ordering.Infrastructure.Database;

namespace OrderPro.Api.Extensions;

internal static class MigrationExtensions
{
    internal static void ApplyMigrations(this IApplicationBuilder app)
    {
        using IServiceScope scope = app.ApplicationServices.CreateScope();

        ApplyMigration<CustomersDbContext>(scope);
        ApplyMigration<IdentityDbContext>(scope);
        ApplyMigration<AssistantDbContext>(scope);
        ApplyMigration<CatalogDbContext>(scope);
        ApplyMigration<EngagementDbContext>(scope);
        ApplyMigration<InventoryDbContext>(scope);
        ApplyMigration<OrderingDbContext>(scope);
    }

    private static void ApplyMigration<TDbContext>(IServiceScope scope)
        where TDbContext : DbContext
    {
        using TDbContext context = scope.ServiceProvider.GetRequiredService<TDbContext>();

        context.Database.Migrate();
    }
}
