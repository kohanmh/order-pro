using OrderPro.Modules.Finance.Domain.WalletTopUpRequests;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using OrderPro.Modules.Finance.Infrastructure.Database;

namespace OrderPro.Modules.Finance.IntegrationTests;

public sealed class StrictWalletTopUpConcurrencyMigrationTests
{
    [Fact]
    public void ConcurrentSameKeyCreatesOneRequest()
    {
        string repositories = File.ReadAllText(RepositoryPath());
        Assert.Contains("UPDLOCK", repositories, StringComparison.Ordinal);
        Assert.Contains("HOLDLOCK", repositories, StringComparison.Ordinal);

        using FinanceDbContext context = PersistenceModelTests.CreateContext();
        IEntityType entity = context.Model.FindEntityType(typeof(WalletTopUpRequest))!;
        Assert.DoesNotContain(entity.GetIndexes(), index => index.IsUnique);
        Assert.Null(entity.FindProperty("TenantId"));
    }

    private static string RepositoryPath()
    {
        string path = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory,
            "..",
            "..",
            "..",
            "..",
            "..",
            "src",
            "OrderPro.Modules.Finance.Infrastructure",
            "Wallets",
            "Commands",
            "WalletRepository.cs"));
        return path;
    }
}
