using Dapper;
using Microsoft.Data.SqlClient;
using OrderPro.Modules.Engagement.Application.Abstractions.Discounts;
using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Domain.Discounts.DiscountTiers;

namespace OrderPro.Modules.Engagement.IntegrationTests;

/// <summary>
/// Real-SQL coverage for independent volume tiers. Runs only when
/// ORDERPRO_ENGAGEMENT_TEST_SQLSERVER points at a disposable SQL Server.
/// </summary>
public sealed class IndependentVolumeTierSqlTests
{
    [Fact]
    public async Task Loader_reads_unit_carton_and_amount_tiers_with_shared_products()
    {
        string? server = Environment.GetEnvironmentVariable("ORDERPRO_ENGAGEMENT_TEST_SQLSERVER");
        if (string.IsNullOrWhiteSpace(server))
        {
            Assert.Skip("ORDERPRO_ENGAGEMENT_TEST_SQLSERVER is not set.");
        }

        string database = $"OrderPro_Engagement_Tiers_{Guid.NewGuid():N}";
        var masterBuilder = new SqlConnectionStringBuilder(server) { InitialCatalog = "master" };
        var dbBuilder = new SqlConnectionStringBuilder(server) { InitialCatalog = database };
        await using (var master = new SqlConnection(masterBuilder.ConnectionString))
        {
            await master.OpenAsync(TestContext.Current.CancellationToken);
            await ExecuteAsync(master, $"CREATE DATABASE [{database}];");
        }

        try
        {
            await using var connection = new SqlConnection(dbBuilder.ConnectionString);
            await connection.OpenAsync(TestContext.Current.CancellationToken);
            await CreateSchemaAsync(connection);

            var discountId = Guid.NewGuid();
            var productA = Guid.NewGuid();
            var productB = Guid.NewGuid();
            var gift = Guid.NewGuid();
            var tier1 = Guid.NewGuid();
            var tier2 = Guid.NewGuid();
            var tier3 = Guid.NewGuid();
            var optionId = Guid.NewGuid();
            await InsertDiscountAsync(connection, discountId, "VOL-IND");
            await InsertTierAsync(connection, tier1, discountId, 1, "Unit", 12, null, "Percent", 2, null);
            await InsertTierAsync(connection, tier2, discountId, 2, "Carton", 3, null, "Percent", 5, null);
            await InsertTierAsync(connection, tier3, discountId, 3, "Amount", 50_000_000, null, "GiftChoice", null, null);
            await InsertTierProductAsync(connection, tier1, productA);
            await InsertTierProductAsync(connection, tier1, productB);
            await InsertTierProductAsync(connection, tier2, productA);
            await InsertTierProductAsync(connection, tier3, productB);
            await ExecuteAsync(
                connection,
                $"INSERT INTO [engagement].DiscountTierGiftOptions (Id, TierId, SortOrder, Title) VALUES ('{optionId}', '{tier3}', 0, N'بسته جایزه');");
            await ExecuteAsync(
                connection,
                $"INSERT INTO [engagement].DiscountTierGiftOptionItems (Id, OptionId, ProductId, Quantity, Unit) VALUES ('{Guid.NewGuid()}', '{optionId}', '{gift}', 1, N'Piece');");

            await using EngagementSchemeReaderFixture reader = await EngagementSchemeReaderFixture.CreateAsync(dbBuilder.ConnectionString);
            IReadOnlyList<DiscountCandidate> candidates = await reader.Schemes.LoadRunningAsync(
                DateTime.UtcNow,
                excludeRequiresCode: false,
                cancellationToken: TestContext.Current.CancellationToken);

            DiscountCandidate loaded = Assert.Single(candidates, item => item.Scheme.Id == discountId);
            Assert.Equal(3, loaded.Tiers.Count);
            Assert.Equal([1, 2, 3], loaded.Tiers.Select(tier => tier.TierOrder).ToArray());
            Assert.Equal(12, loaded.Tiers[0].MinQuantity);
            Assert.Equal(3m, loaded.Tiers[1].MinCartons);
            Assert.Equal(50_000_000L, loaded.Tiers[2].MinAmount);
            Assert.Contains(productA, loaded.Tiers[0].ProductIds);
            Assert.Contains(productB, loaded.Tiers[0].ProductIds);
            Assert.Contains(productA, loaded.Tiers[1].ProductIds);
            Assert.DoesNotContain(productB, loaded.Tiers[1].ProductIds);
            DiscountTierGiftOption option = Assert.Single(loaded.Tiers[2].GiftOptions);
            Assert.Equal("بسته جایزه", option.Title);
            Assert.Equal(gift, Assert.Single(option.Items).ProductId);

            long from = await connection.ExecuteScalarAsync<long>(
                "SELECT MinAmount FROM [engagement].DiscountTiers WHERE Id = @Id",
                new { Id = tier3 });
            Assert.Equal(50_000_000L, from);
        }
        finally
        {
            await using var master = new SqlConnection(masterBuilder.ConnectionString);
            await master.OpenAsync(TestContext.Current.CancellationToken);
            await ExecuteAsync(
                master,
                $"ALTER DATABASE [{database}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{database}];");
        }
    }

    private static async Task CreateSchemaAsync(SqlConnection connection)
    {
        await ExecuteAsync(connection, "CREATE SCHEMA [engagement];");
        await ExecuteAsync(
            connection,
            """
            CREATE TABLE [engagement].Discounts (
                Id uniqueidentifier NOT NULL PRIMARY KEY,
                Name nvarchar(200) NOT NULL,
                Code nvarchar(50) NOT NULL,
                RequiresCode bit NOT NULL,
                Category nvarchar(20) NOT NULL,
                ValueKind nvarchar(20) NOT NULL,
                Value decimal(18,2) NOT NULL,
                MinimumCartAmount decimal(18,2) NOT NULL,
                MaximumDiscountAmount decimal(18,2) NOT NULL,
                PaymentMethodId uniqueidentifier NULL,
                MinimumQuantity int NOT NULL,
                IsExclusive bit NOT NULL,
                IsActive bit NOT NULL,
                StartsAtUtc datetime2 NULL,
                EndsAtUtc datetime2 NULL,
                Priority int NOT NULL,
                UsageLimit int NOT NULL,
                UsageCount int NOT NULL,
                ReservedUsageCount int NOT NULL,
                MaximumDiscountedQuantity int NOT NULL,
                DiscountedQuantity int NOT NULL,
                ReservedDiscountedQuantity int NOT NULL,
                ComboRulesJson nvarchar(max) NULL,
                OutsourceId decimal(18,2) NULL,
                OutsourceProductDiscountGroupId decimal(18,2) NULL,
                ImagePath nvarchar(1000) NULL,
                CreatedAtUtc datetime2 NOT NULL,
                RowVersion rowversion NOT NULL);
            CREATE TABLE [engagement].DiscountTiers (
                Id uniqueidentifier NOT NULL PRIMARY KEY,
                DiscountId uniqueidentifier NOT NULL,
                ThresholdFrom decimal(18,6) NULL,
                ThresholdTo decimal(18,6) NULL,
                RewardKind nvarchar(20) NOT NULL,
                PercentValue decimal(9,4) NULL,
                FixedAmount decimal(18,2) NULL,
                TierOrder int NOT NULL,
                CalculationBasis nvarchar(10) NOT NULL,
                MinDistinctProducts int NULL,
                MaxDistinctProducts int NULL,
                MinQuantity int NULL,
                MaxQuantity int NULL,
                MinCartons decimal(18,6) NULL,
                MaxCartons decimal(18,6) NULL,
                MinAmount bigint NULL,
                MaxAmount bigint NULL,
                RewardScope tinyint NOT NULL DEFAULT 0);
            CREATE TABLE [engagement].DiscountTierProducts (
                Id uniqueidentifier NOT NULL PRIMARY KEY,
                DiscountTierId uniqueidentifier NOT NULL,
                ProductId uniqueidentifier NOT NULL,
                MinQuantity int NULL,
                MaxQuantity int NULL,
                IsRequired bit NOT NULL DEFAULT 0);
            CREATE TABLE [engagement].DiscountTierGiftOptions (
                Id uniqueidentifier NOT NULL PRIMARY KEY,
                TierId uniqueidentifier NOT NULL,
                SortOrder int NOT NULL,
                Title nvarchar(200) NOT NULL);
            CREATE TABLE [engagement].DiscountTierGiftOptionItems (
                Id uniqueidentifier NOT NULL PRIMARY KEY,
                OptionId uniqueidentifier NOT NULL,
                ProductId uniqueidentifier NOT NULL,
                Quantity int NOT NULL,
                Unit nvarchar(20) NOT NULL);
            CREATE TABLE [engagement].DiscountProducts (
                Id uniqueidentifier NOT NULL, DiscountId uniqueidentifier NOT NULL, ProductId uniqueidentifier NOT NULL, Quantity int NOT NULL);
            CREATE TABLE [engagement].DiscountCatalogCategories (
                Id uniqueidentifier NOT NULL, DiscountId uniqueidentifier NOT NULL, CategoryId uniqueidentifier NOT NULL);
            CREATE TABLE [engagement].DiscountCustomers (
                Id uniqueidentifier NOT NULL, DiscountId uniqueidentifier NOT NULL, CustomerId uniqueidentifier NOT NULL);
            CREATE TABLE [engagement].DiscountCustomerCategories (
                Id uniqueidentifier NOT NULL, DiscountId uniqueidentifier NOT NULL, CustomerCategoryId uniqueidentifier NOT NULL);
            CREATE TABLE [engagement].DiscountStoreCategories (
                Id uniqueidentifier NOT NULL, DiscountId uniqueidentifier NOT NULL, StoreCategoryId uniqueidentifier NOT NULL);
            CREATE TABLE [engagement].DiscountVendors (
                Id uniqueidentifier NOT NULL, DiscountId uniqueidentifier NOT NULL, VendorId uniqueidentifier NOT NULL);
            """);
    }

    private static Task InsertDiscountAsync(SqlConnection connection, Guid id, string code) =>
        ExecuteAsync(
            connection,
            $"""
            INSERT INTO [engagement].Discounts
                (Id, Name, Code, RequiresCode, Category, ValueKind, Value, MinimumCartAmount,
                 MaximumDiscountAmount, PaymentMethodId, MinimumQuantity, IsExclusive,
                 IsActive, StartsAtUtc, EndsAtUtc, Priority, UsageLimit, UsageCount, ReservedUsageCount,
                 MaximumDiscountedQuantity, DiscountedQuantity, ReservedDiscountedQuantity, CreatedAtUtc)
            VALUES
                ('{id}', '{code}', '{code}', 0, 'Volume', 'Percent', 0, 0, 0, NULL, 0, 0,
                 1, NULL, NULL, 1, 0, 0, 0, 0, 0, 0, SYSUTCDATETIME());
            """);

    private static Task InsertTierAsync(
        SqlConnection connection,
        Guid id,
        Guid discountId,
        int order,
        string basis,
        decimal from,
        decimal? to,
        string reward,
        decimal? percent,
        decimal? fixedAmount) =>
        ExecuteAsync(
            connection,
            $"""
            INSERT INTO [engagement].DiscountTiers
                (Id, DiscountId, ThresholdFrom, ThresholdTo, RewardKind, PercentValue, FixedAmount, TierOrder, CalculationBasis,
                 MinQuantity, MaxQuantity, MinCartons, MaxCartons, MinAmount, MaxAmount, RewardScope)
            VALUES
                ('{id}', '{discountId}', {from.ToString(System.Globalization.CultureInfo.InvariantCulture)},
                 {(to is null ? "NULL" : to.Value.ToString(System.Globalization.CultureInfo.InvariantCulture))},
                 N'{reward}',
                 {(percent is null ? "NULL" : percent.Value.ToString(System.Globalization.CultureInfo.InvariantCulture))},
                 {(fixedAmount is null ? "NULL" : fixedAmount.Value.ToString(System.Globalization.CultureInfo.InvariantCulture))},
                 {order}, N'{basis}',
                 {(basis == "Unit" ? ((int)from).ToString(System.Globalization.CultureInfo.InvariantCulture) : "NULL")},
                 {(basis == "Unit" && to is not null ? ((int)to.Value).ToString(System.Globalization.CultureInfo.InvariantCulture) : "NULL")},
                 {(basis == "Carton" ? from.ToString(System.Globalization.CultureInfo.InvariantCulture) : "NULL")},
                 {(basis == "Carton" && to is not null ? to.Value.ToString(System.Globalization.CultureInfo.InvariantCulture) : "NULL")},
                 {(basis == "Amount" ? ((long)from).ToString(System.Globalization.CultureInfo.InvariantCulture) : "NULL")},
                 {(basis == "Amount" && to is not null ? ((long)to.Value).ToString(System.Globalization.CultureInfo.InvariantCulture) : "NULL")},
                 0);
            """);

    private static Task InsertTierProductAsync(SqlConnection connection, Guid tierId, Guid productId) =>
        ExecuteAsync(
            connection,
            $"INSERT INTO [engagement].DiscountTierProducts (Id, DiscountTierId, ProductId) VALUES ('{Guid.NewGuid()}', '{tierId}', '{productId}');");

    private static async Task ExecuteAsync(SqlConnection connection, string sql)
    {
#pragma warning disable CA2100
        await using var command = new SqlCommand(sql, connection);
#pragma warning restore CA2100
        await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
    }
}
