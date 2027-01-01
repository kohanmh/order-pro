using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Engagement.Infrastructure;
using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Engagement.Application.Abstractions.Discounts;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.GetAmazingProductCandidates;
using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Infrastructure.Database;

namespace OrderPro.Modules.Engagement.IntegrationTests;

/// <summary>
/// Real-SQL coverage that volume schemes load from per-tier basis after the
/// header QuantityUnit column is gone, including upgrade from the previous schema.
/// </summary>
public sealed class VolumeQuantityUnitDropSqlTests
{
    [Fact]
    public async Task Amazing_loader_reads_independent_tiers_without_header_quantity_unit()
    {
        string? server = Environment.GetEnvironmentVariable("ORDERPRO_ENGAGEMENT_TEST_SQLSERVER");
        if (string.IsNullOrWhiteSpace(server))
        {
            Assert.Skip("ORDERPRO_ENGAGEMENT_TEST_SQLSERVER is not set.");
        }

        string database = $"OrderPro_Engagement_QtyDrop_{Guid.NewGuid():N}";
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
            await CreateCurrentSchemaAsync(connection);

            var discountId = Guid.NewGuid();
            var productA = Guid.NewGuid();
            var productB = Guid.NewGuid();
            var productC = Guid.NewGuid();
            var gift = Guid.NewGuid();
            var tier1 = Guid.NewGuid();
            var tier2 = Guid.NewGuid();
            var tier3 = Guid.NewGuid();
            var optionId = Guid.NewGuid();
            await InsertVolumeDiscountAsync(connection, discountId, "VOL-DROP");
            await InsertTierAsync(connection, tier1, discountId, 1, "Unit", 12, "Percent", 3, null);
            await InsertTierAsync(connection, tier2, discountId, 2, "Carton", 5, "FixedAmount", null, 500_000);
            await InsertTierAsync(connection, tier3, discountId, 3, "Amount", 100_000_000, "GiftChoice", null, null);
            await InsertTierProductAsync(connection, tier1, productA);
            await InsertTierProductAsync(connection, tier1, productB);
            await InsertTierProductAsync(connection, tier2, productB);
            await InsertTierProductAsync(connection, tier2, productC);
            await InsertTierProductAsync(connection, tier3, productA);
            await InsertTierProductAsync(connection, tier3, productC);
            await ExecuteAsync(
                connection,
                $"INSERT INTO [engagement].DiscountTierGiftOptions (Id, TierId, SortOrder, Title) VALUES ('{optionId}', '{tier3}', 0, N'جایزه');");
            await ExecuteAsync(
                connection,
                $"INSERT INTO [engagement].DiscountTierGiftOptionItems (Id, OptionId, ProductId, Quantity, Unit) VALUES ('{Guid.NewGuid()}', '{optionId}', '{gift}', 1, N'Piece');");

            IReadOnlyList<AmazingDiscountCandidate> loaded = await LoadAmazingAsync(dbBuilder.ConnectionString,
                DateTime.UtcNow,
                Guid.NewGuid(),
                [],
                [],
                [],
                TestContext.Current.CancellationToken);

            AmazingDiscountCandidate candidate = Assert.Single(loaded, item => item.DiscountId == discountId);
            Assert.Equal(3, candidate.Tiers.Count);
            Assert.Equal(12m, candidate.Tiers[0].MinQuantity);
            Assert.Equal(5m, candidate.Tiers[1].MinCartons);
            Assert.Equal(100_000_000m, candidate.Tiers[2].MinAmount);
            Assert.Equal("Percent", candidate.Tiers[0].RewardKind);
            Assert.Equal("FixedAmount", candidate.Tiers[1].RewardKind);
            Assert.Equal("GiftChoice", candidate.Tiers[2].RewardKind);
            Assert.Equal(12m, candidate.Tiers[0].MinQuantity);
            Assert.Equal(5m, candidate.Tiers[1].MinCartons);
            Assert.Equal(100_000_000m, candidate.Tiers[2].MinAmount);
            Assert.Contains(productA, candidate.Tiers[0].ProductIds!);
            Assert.Contains(productB, candidate.Tiers[0].ProductIds!);
            Assert.DoesNotContain(productC, candidate.Tiers[0].ProductIds!);
            Assert.Contains(productB, candidate.Tiers[1].ProductIds!);
            Assert.Contains(productC, candidate.Tiers[1].ProductIds!);
            Assert.Equal(0m, candidate.Tiers[2].Value);

            IReadOnlyList<DiscountCandidate> schemes = await LoadSchemesAsync(dbBuilder.ConnectionString,
                DateTime.UtcNow,
                excludeRequiresCode: false,
                cancellationToken: TestContext.Current.CancellationToken);
            DiscountCandidate scheme = Assert.Single(schemes, item => item.Scheme.Id == discountId);
            Assert.Equal(3, scheme.Tiers.Count);
            Assert.Equal(12, scheme.Tiers[0].MinQuantity);
            Assert.Equal(5m, scheme.Tiers[1].MinCartons);
            Assert.Equal(100_000_000L, scheme.Tiers[2].MinAmount);
        }
        finally
        {
            await DropDatabaseAsync(masterBuilder.ConnectionString, database);
        }
    }

    [Fact]
    public async Task Upgrade_from_empty_header_unit_then_loader_succeeds()
    {
        string? server = Environment.GetEnvironmentVariable("ORDERPRO_ENGAGEMENT_TEST_SQLSERVER");
        if (string.IsNullOrWhiteSpace(server))
        {
            Assert.Skip("ORDERPRO_ENGAGEMENT_TEST_SQLSERVER is not set.");
        }

        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        var connection = new SqlConnectionStringBuilder(server)
        {
            InitialCatalog = $"OrderPro_Engagement_QtyUpgrade_{Guid.NewGuid():N}"
        };
        DbContextOptions<EngagementDbContext> options = new DbContextOptionsBuilder<EngagementDbContext>()
            .UseSqlServer(connection.ConnectionString)
            .Options;
        await using var db = new EngagementDbContext(options);
        await db.Database.MigrateAsync("20261227120000_DeactivateInvalidVolumeSchemes", cancellationToken);

        var discountId = Guid.NewGuid();
        var productA = Guid.NewGuid();
        var productB = Guid.NewGuid();
        var productC = Guid.NewGuid();
        var gift = Guid.NewGuid();
        var tier1 = Guid.NewGuid();
        var tier2 = Guid.NewGuid();
        var tier3 = Guid.NewGuid();
        var optionId = Guid.NewGuid();
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO [engagement].[Discounts]
                (Id, Name, Code, RequiresCode, Category, ValueKind, Value, MinimumCartAmount,
                 MaximumDiscountAmount, QuantityUnit, MinimumQuantity, IsExclusive, IsActive,
                 Priority, UsageLimit, UsageCount, ReservedUsageCount, MaximumDiscountedQuantity,
                 DiscountedQuantity, ReservedDiscountedQuantity, CreatedAtUtc)
            VALUES ({discountId}, N'طرح حجمی', N'VOL-EMPTY', 0, N'Volume', N'Percent', 0, 0,
                    0, N'', 0, 0, 1, 1, 0, 0, 0, 0, 0, 0, SYSUTCDATETIME());
            INSERT INTO [engagement].[DiscountTiers]
                (Id, DiscountId, ThresholdFrom, ThresholdTo, RewardKind, PercentValue, FixedAmount, TierOrder, CalculationBasis)
            VALUES
                ({tier1}, {discountId}, 12, NULL, N'Percent', 3, NULL, 1, N'Unit'),
                ({tier2}, {discountId}, 5, NULL, N'FixedAmount', NULL, 500000, 2, N'Carton'),
                ({tier3}, {discountId}, 100000000, NULL, N'GiftChoice', NULL, NULL, 3, N'Amount');
            INSERT INTO [engagement].[DiscountTierProducts] (Id, DiscountTierId, ProductId)
            VALUES
                (NEWID(), {tier1}, {productA}), (NEWID(), {tier1}, {productB}),
                (NEWID(), {tier2}, {productB}), (NEWID(), {tier2}, {productC}),
                (NEWID(), {tier3}, {productA}), (NEWID(), {tier3}, {productC});
            INSERT INTO [engagement].[DiscountTierGiftOptions] (Id, TierId, SortOrder, Title)
            VALUES ({optionId}, {tier3}, 0, N'جایزه');
            INSERT INTO [engagement].[DiscountTierGiftOptionItems] (Id, OptionId, ProductId, Quantity, Unit)
            VALUES (NEWID(), {optionId}, {gift}, 1, N'Piece');
            """, cancellationToken);

        await db.Database.MigrateAsync(cancellationToken);

        await using var sql = new SqlConnection(connection.ConnectionString);
        await sql.OpenAsync(cancellationToken);
        int remaining = await sql.ExecuteScalarAsync<int>(
            """
            SELECT COUNT(*)
            FROM sys.columns
            WHERE object_id = OBJECT_ID(N'[engagement].[Discounts]')
              AND name = N'QuantityUnit'
            """);
        Assert.Equal(0, remaining);

        IReadOnlyList<AmazingDiscountCandidate> loaded = await LoadAmazingAsync(connection.ConnectionString,
            DateTime.UtcNow,
            Guid.NewGuid(),
            [],
            [],
            [],
            cancellationToken);
        AmazingDiscountCandidate candidate = Assert.Single(loaded, item => item.DiscountId == discountId);
        Assert.Equal(3, candidate.Tiers.Count);
        Assert.Equal([12m, 5m, 100_000_000m], candidate.Tiers.Select(tier => tier.MinQuantity ?? tier.MinCartons ?? tier.MinAmount).ToArray());
        Assert.Equal(["Percent", "FixedAmount", "GiftChoice"], candidate.Tiers.Select(tier => tier.RewardKind).ToArray());
    }

    [Fact]
    public async Task Invalid_volume_tier_is_skipped_without_dropping_valid_schemes()
    {
        string? server = Environment.GetEnvironmentVariable("ORDERPRO_ENGAGEMENT_TEST_SQLSERVER");
        if (string.IsNullOrWhiteSpace(server))
        {
            Assert.Skip("ORDERPRO_ENGAGEMENT_TEST_SQLSERVER is not set.");
        }

        string database = $"OrderPro_Engagement_QtySkip_{Guid.NewGuid():N}";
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
            await CreateCurrentSchemaAsync(connection);

            var validId = Guid.NewGuid();
            var invalidId = Guid.NewGuid();
            var productId = Guid.NewGuid();
            var validTier = Guid.NewGuid();
            var invalidTier = Guid.NewGuid();
            await InsertVolumeDiscountAsync(connection, validId, "VOL-OK");
            await InsertVolumeDiscountAsync(connection, invalidId, "VOL-BAD");
            await InsertTierAsync(connection, validTier, validId, 1, "Unit", 12, "Percent", 3, null);
            await InsertTierAsync(connection, invalidTier, invalidId, 1, "Unknown", 12, "Percent", 3, null);
            await InsertTierProductAsync(connection, validTier, productId);
            await InsertTierProductAsync(connection, invalidTier, productId);

            DiscountSchemeLoadTelemetry.End();
            DiscountSchemeLoadTelemetry.Begin();
            IReadOnlyList<DiscountCandidate> schemes = await LoadSchemesAsync(dbBuilder.ConnectionString,
                DateTime.UtcNow,
                excludeRequiresCode: false,
                cancellationToken: TestContext.Current.CancellationToken);
            Assert.Single(schemes, item => item.Scheme.Id == validId);
            Assert.DoesNotContain(schemes, item => item.Scheme.Id == invalidId);
            DiscountSchemeLoadTelemetry? loaderTelemetry = DiscountSchemeLoadTelemetry.Current;
            Assert.NotNull(loaderTelemetry);
            Assert.Contains(invalidId, loaderTelemetry.SkippedInvalidVolumeSchemeIds);
            DiscountSchemeLoadTelemetry.End();

            DiscountSchemeLoadTelemetry.Begin();
            IReadOnlyList<AmazingDiscountCandidate> amazing = await LoadAmazingAsync(dbBuilder.ConnectionString,
                DateTime.UtcNow,
                Guid.NewGuid(),
                [],
                [],
                [],
                TestContext.Current.CancellationToken);
            Assert.Contains(amazing, item => item.DiscountId == validId);
            Assert.DoesNotContain(amazing, item => item.DiscountId == invalidId);
            DiscountSchemeLoadTelemetry? amazingTelemetry = DiscountSchemeLoadTelemetry.Current;
            Assert.NotNull(amazingTelemetry);
            Assert.Contains(invalidId, amazingTelemetry.SkippedInvalidVolumeSchemeIds);
            DiscountSchemeLoadTelemetry.End();
        }
        finally
        {
            await DropDatabaseAsync(masterBuilder.ConnectionString, database);
        }
    }

    private static async Task CreateCurrentSchemaAsync(SqlConnection connection)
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

    private static Task InsertVolumeDiscountAsync(SqlConnection connection, Guid id, string code) =>
        ExecuteAsync(
            connection,
            $"""
            INSERT INTO [engagement].Discounts
                (Id, Name, Code, RequiresCode, Category, ValueKind, Value, MinimumCartAmount,
                 MaximumDiscountAmount, PaymentMethodId, MinimumQuantity, IsExclusive,
                 IsActive, StartsAtUtc, EndsAtUtc, Priority, UsageLimit, UsageCount, ReservedUsageCount,
                 MaximumDiscountedQuantity, DiscountedQuantity, ReservedDiscountedQuantity, CreatedAtUtc)
            VALUES
                ('{id}', N'{code}', N'{code}', 0, N'Volume', N'Percent', 0, 0, 0, NULL, 0, 0,
                 1, NULL, NULL, 1, 0, 0, 0, 0, 0, 0, SYSUTCDATETIME());
            """);

    private static Task InsertTierAsync(
        SqlConnection connection,
        Guid id,
        Guid discountId,
        int order,
        string basis,
        decimal from,
        string reward,
        decimal? percent,
        decimal? fixedAmount) =>
        ExecuteAsync(
            connection,
            $"""
            INSERT INTO [engagement].DiscountTiers
                (Id, DiscountId, ThresholdFrom, ThresholdTo, RewardKind, PercentValue, FixedAmount, TierOrder, CalculationBasis,
                 MinQuantity, MinCartons, MinAmount, RewardScope)
            VALUES
                ('{id}', '{discountId}', {from.ToString(System.Globalization.CultureInfo.InvariantCulture)},
                 NULL, N'{reward}',
                 {(percent is null ? "NULL" : percent.Value.ToString(System.Globalization.CultureInfo.InvariantCulture))},
                 {(fixedAmount is null ? "NULL" : fixedAmount.Value.ToString(System.Globalization.CultureInfo.InvariantCulture))},
                 {order}, N'{basis}',
                 {(basis == "Unit" ? ((int)from).ToString(System.Globalization.CultureInfo.InvariantCulture) : "NULL")},
                 {(basis == "Carton" ? from.ToString(System.Globalization.CultureInfo.InvariantCulture) : "NULL")},
                 {(basis == "Amount" ? ((long)from).ToString(System.Globalization.CultureInfo.InvariantCulture) : "NULL")},
                 0);
            """);

    private static Task InsertTierProductAsync(SqlConnection connection, Guid tierId, Guid productId) =>
        ExecuteAsync(
            connection,
            $"INSERT INTO [engagement].DiscountTierProducts (Id, DiscountTierId, ProductId) VALUES ('{Guid.NewGuid()}', '{tierId}', '{productId}');");

    private static async Task DropDatabaseAsync(string masterConnection, string database)
    {
        await using var master = new SqlConnection(masterConnection);
        await master.OpenAsync(TestContext.Current.CancellationToken);
        await ExecuteAsync(
            master,
            $"ALTER DATABASE [{database}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{database}];");
    }

    private static async Task ExecuteAsync(SqlConnection connection, string sql)
    {
#pragma warning disable CA2100
        await using var command = new SqlCommand(sql, connection);
#pragma warning restore CA2100
        await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
    }

    private static ServiceProvider QueryProvider(string connectionString)
    {
        IServiceCollection services = new ServiceCollection().AddLogging();
        services.AddModuleReadPersistence<EngagementQueryModule>(new ConfigurationBuilder().Build(), "engagement", "engagement",
            typeof(EngagementInfrastructure).Assembly, true, [], enforceSchemaOwnership: true,
            readConnections: new DbConnectionFactory(connectionString));
        return services.BuildServiceProvider();
    }

    private static async Task<IReadOnlyList<AmazingDiscountCandidate>> LoadAmazingAsync(string connectionString,
        DateTime now, Guid customerId, IReadOnlyCollection<Guid> customerCategoryIds,
        IReadOnlyCollection<Guid> storeCategoryIds, IReadOnlyCollection<string> couponCodes, CancellationToken cancellationToken)
    {
        await using ServiceProvider provider = QueryProvider(connectionString);
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IAmazingProductCandidateQueryRepository>()
            .LoadAsync(now, customerId, customerCategoryIds, storeCategoryIds, couponCodes, null, cancellationToken);
    }

    private static async Task<IReadOnlyList<DiscountCandidate>> LoadSchemesAsync(string connectionString,
        DateTime now, bool excludeRequiresCode, CancellationToken cancellationToken)
    {
        await using ServiceProvider provider = QueryProvider(connectionString);
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IDiscountSchemeQueryRepository>()
            .LoadRunningAsync(now, excludeRequiresCode, cancellationToken: cancellationToken);
    }
}
