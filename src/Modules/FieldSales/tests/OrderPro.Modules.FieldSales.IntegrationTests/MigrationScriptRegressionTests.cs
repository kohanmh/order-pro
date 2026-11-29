using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using OrderPro.Modules.FieldSales.Infrastructure.Database;

namespace OrderPro.Modules.FieldSales.IntegrationTests;

public sealed class MigrationScriptRegressionTests
{
    private const string InitialMigration = "20261121033930_Create Database";
    private const string MappingRetirement = "20261129045619_Create Database";

    [Fact]
    public void FullMigrationChainCreatesOwnedRouteTablesOnlyOnce()
    {
        using FieldSalesDbContext context = CreateContext();
        string script = context.GetService<IMigrator>().GenerateScript();

        Assert.Equal(1, Count(script, "CREATE TABLE [fieldsales].[SalesRoutes]"));
        Assert.Equal(1, Count(script, "CREATE TABLE [fieldsales].[RouteVisits]"));
        Assert.Equal(1, Count(script, "CREATE TABLE [fieldsales].[AssistedOrders]"));
        Assert.Equal(1, Count(script, "CREATE TABLE [fieldsales].[InboxMessages]"));
    }

    [Fact]
    public void ExistingFieldSalesDatabaseUpgradeDoesNotRebuildOrDropTables()
    {
        using FieldSalesDbContext context = CreateContext();
        IMigrationsAssembly migrations = context.GetService<IMigrationsAssembly>();
        Assert.Contains(InitialMigration, migrations.Migrations.Keys);
        Assert.Contains(MappingRetirement, migrations.Migrations.Keys);

        string script = context.GetService<IMigrator>().GenerateScript(
            InitialMigration,
            MappingRetirement,
            MigrationsSqlGenerationOptions.Idempotent);

        Assert.Contains("[fieldsales].[__EFMigrationsHistory]", script);
        Assert.DoesNotContain("CREATE TABLE", script, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("DROP TABLE", script, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("ALTER TABLE", script, StringComparison.OrdinalIgnoreCase);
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

    private static int Count(string value, string token) =>
        value.Split(token, StringSplitOptions.None).Length - 1;
}
