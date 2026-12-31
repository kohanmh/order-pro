using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using OrderPro.Modules.FieldSales.Infrastructure.Database;

namespace OrderPro.Modules.FieldSales.IntegrationTests;

public sealed class MigrationScriptRegressionTests
{
    private const string AppliedMigration = "20261201081453_Create Database";

    [Fact]
    public void OnlyAppliedAndAdditiveInfrastructureMigrationsExist()
    {
        using FieldSalesDbContext context = CreateContext();
        IMigrationsAssembly migrations = context.GetService<IMigrationsAssembly>();

        Assert.Equal([AppliedMigration, "20261231195245_UnifyFieldSalesInfrastructure"], migrations.Migrations.Keys.OrderBy(id => id, StringComparer.Ordinal));
    }

    [Fact]
    public void AppliedMigrationCreatesTheCurrentSchema()
    {
        using FieldSalesDbContext context = CreateContext();
        string script = context.GetService<IMigrator>().GenerateScript(
            fromMigration: null,
            toMigration: AppliedMigration,
            options: MigrationsSqlGenerationOptions.Idempotent);

        Assert.Contains("[fieldsales].[__EFMigrationsHistory]", script);
        Assert.Contains(AppliedMigration, script);
        Assert.Contains("CREATE TABLE [fieldsales].[SalesRoutes]", script, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("CREATE TABLE [fieldsales].[SalesLines]", script, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("CREATE TABLE [fieldsales].[RouteVisits]", script, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("CREATE TABLE [fieldsales].[AssistedOrders]", script, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("DROP TABLE", script, StringComparison.OrdinalIgnoreCase);
    }

    private static FieldSalesDbContext CreateContext()
    {
        DbContextOptions<FieldSalesDbContext> options = new DbContextOptionsBuilder<FieldSalesDbContext>()
            .UseSqlServer(
                "Server=localhost;Database=MigrationScriptOnly;User Id=sa;Password=NotUsed_123!;TrustServerCertificate=True",
                sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", "fieldsales"))
            .Options;
        return new FieldSalesDbContext(options);
    }
}
