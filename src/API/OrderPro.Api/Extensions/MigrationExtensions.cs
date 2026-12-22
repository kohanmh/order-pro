using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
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

        string? customersMigrationConnection = scope.ServiceProvider.GetRequiredService<IConfiguration>()
            .GetConnectionString("CustomersMigrationDatabase");
        if (!string.IsNullOrWhiteSpace(customersMigrationConnection))
        {
            DbContextOptions<CustomersDbContext> options = new DbContextOptionsBuilder<CustomersDbContext>()
                .UseSqlServer(customersMigrationConnection,
                    sql => sql.MigrationsHistoryTable(HistoryRepository.DefaultTableName, "customers"))
                .Options;
            using var customers = new CustomersDbContext(options);
            customers.Database.Migrate();
        }
        ApplyMigration<IdentityDbContext>(scope);
        ApplyMigration<AssistantDbContext>(scope);
        ApplyMigration<CatalogDbContext>(scope);
        ApplyMigration<EngagementDbContext>(scope);
    }

    private static void ApplyMigration<TDbContext>(IServiceScope scope)
        where TDbContext : DbContext
    {
        using TDbContext context = scope.ServiceProvider.GetRequiredService<TDbContext>();

        context.Database.Migrate();
    }
}
