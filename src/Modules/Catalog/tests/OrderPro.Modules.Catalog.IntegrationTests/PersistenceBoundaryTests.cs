using FluentAssertions;
using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using OrderPro.Modules.Catalog.Infrastructure.Database;

namespace OrderPro.Modules.Catalog.IntegrationTests;

public sealed class PersistenceBoundaryTests
{
    [Fact]
    public void Product_stock_alert_migration_creates_table_and_pending_unique_index()
    {
        DbContextOptions<CatalogDbContext> options = new DbContextOptionsBuilder<CatalogDbContext>()
            .UseSqlServer("Server=localhost;Database=ModelOnly;Integrated Security=True;TrustServerCertificate=True")
            .Options;
        using var context = new CatalogDbContext(options);
        string sql = context.GetService<IMigrator>().GenerateScript(
            fromMigration: "20261129055414_AddRetryAndDeadLetterFieldsToOutboxInbox",
            toMigration: "20261205085156_AddProductStockAlerts");

        Assert.Contains("CREATE TABLE [catalog].[ProductStockAlerts]", sql, StringComparison.Ordinal);
        Assert.Contains(
            "ON [catalog].[ProductStockAlerts] ([VendorProductId], [UserId], [CustomerId], [StoreId]) WHERE [Status] = 0",
            sql, StringComparison.Ordinal);
        Assert.Contains("CREATE UNIQUE INDEX", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void Infrastructure_contains_persistence_boundary()
    {
        var infrastructure = Assembly.Load("OrderPro.Modules.Catalog.Infrastructure");
        infrastructure.GetTypes().Any(type =>
            type.Name.Contains("DbContext", StringComparison.Ordinal) ||
            type.Name.Contains("Repository", StringComparison.Ordinal) ||
            type.Namespace?.Contains("Persistence", StringComparison.Ordinal) == true).Should().BeTrue();
    }

    [Fact]
    public void Infrastructure_contains_database_model_or_migrations()
    {
        var infrastructure = Assembly.Load("OrderPro.Modules.Catalog.Infrastructure");
        infrastructure.GetTypes().Any(type =>
            type.Name.Contains("DbContext", StringComparison.Ordinal) ||
            type.Namespace?.Contains("Migrations", StringComparison.Ordinal) == true ||
            type.Name.Contains("Configuration", StringComparison.Ordinal)).Should().BeTrue();
    }
}
