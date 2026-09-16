using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using OrderPro.Modules.FieldSales.Infrastructure.Database;

namespace OrderPro.Modules.FieldSales.IntegrationTests;

public sealed class MigrationScriptRegressionTests
{
    [Fact]
    public void FullMigrationChainCreatesOwnedRouteTablesOnlyOnce()
    {
        DbContextOptions<FieldSalesDbContext> options = new DbContextOptionsBuilder<FieldSalesDbContext>()
            .UseSqlServer("Server=localhost;Database=MigrationScriptOnly;User Id=sa;Password=NotUsed_123!;TrustServerCertificate=True")
            .Options;
        using var context = new FieldSalesDbContext(options);

        string script = context.GetService<IMigrator>().GenerateScript();

        Assert.Equal(1, Count(script, "CREATE TABLE [fieldsales].[SalesRoutes]"));
        Assert.Equal(1, Count(script, "CREATE TABLE [fieldsales].[RouteVisits]"));
        Assert.Equal(1, Count(script, "CREATE TABLE [fieldsales].[AssistedOrders]"));
        Assert.DoesNotContain("CREATE TABLE [fieldsales].[InboxMessages]", script, StringComparison.Ordinal);
    }

    private static int Count(string value, string token) =>
        value.Split(token, StringSplitOptions.None).Length - 1;
}
