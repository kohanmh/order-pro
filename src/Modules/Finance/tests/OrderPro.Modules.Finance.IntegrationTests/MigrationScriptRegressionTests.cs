using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using OrderPro.Modules.Finance.Infrastructure.Database;

namespace OrderPro.Modules.Finance.IntegrationTests;

public sealed class MigrationScriptRegressionTests
{
    [Fact]
    public void CreditNoteMigrationCreatesColumnsBeforeItsConstraints()
    {
        DbContextOptions<FinanceDbContext> options = new DbContextOptionsBuilder<FinanceDbContext>()
            .UseSqlServer("Server=localhost;Database=MigrationScriptOnly;User Id=sa;Password=NotUsed_123!;TrustServerCertificate=True")
            .Options;
        using var context = new FinanceDbContext(options);

        string script = context.GetService<IMigrator>().GenerateScript();
        int createStart = script.IndexOf("CREATE TABLE [finance].[CreditNotes]", StringComparison.Ordinal);
        Assert.True(createStart >= 0);
        int createEnd = script.IndexOf(';', createStart);
        string createTable = script[createStart..createEnd];

        Assert.Contains("[TotalMinorUnits] bigint NOT NULL", createTable, StringComparison.Ordinal);
        Assert.Contains("[IssuedAtUtc] datetime2 NOT NULL", createTable, StringComparison.Ordinal);
        Assert.Equal(1, Count(script, "CREATE TABLE [finance].[InboxMessages]"));
        Assert.Equal(1, Count(script, "CREATE TABLE [finance].[OutboxMessages]"));
    }

    private static int Count(string value, string token) =>
        value.Split(token, StringSplitOptions.None).Length - 1;
}
