using Microsoft.Data.SqlClient;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Discounts;
using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Domain.Discounts.DiscountTiers;

namespace OrderPro.Modules.Engagement.IntegrationTests;

/// <summary>
/// Real-SQL check that the scheme loader carries decimal carton tier bounds and
/// the quantity unit end to end. Runs only when ORDERPRO_ENGAGEMENT_TEST_SQLSERVER
/// points at a disposable SQL Server; the database it creates is dropped afterwards.
/// The DDL mirrors the intended decimal tier columns.
/// </summary>
public sealed class CartonTierLoadingSqlTests
{
    [Fact]
    public async Task Loader_reads_decimal_bounds_and_carton_and_piece_units()
    {
        string? server = Environment.GetEnvironmentVariable("ORDERPRO_ENGAGEMENT_TEST_SQLSERVER");
        if (string.IsNullOrWhiteSpace(server))
        {
            Assert.Skip("ORDERPRO_ENGAGEMENT_TEST_SQLSERVER is not set.");
        }

        string database = $"OrderPro_Engagement_Carton_{Guid.NewGuid():N}";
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

            var cartonId = Guid.NewGuid();
            var pieceId = Guid.NewGuid();
            var cartonTierId = Guid.NewGuid();
            var pieceTierId = Guid.NewGuid();
            var cartonProductA = Guid.NewGuid();
            var cartonProductB = Guid.NewGuid();
            var pieceProductId = Guid.NewGuid();
            await InsertDiscountAsync(connection, cartonId, "CARTON10");
            await InsertDiscountAsync(connection, pieceId, "PIECE10");
            // Carton tier: 0.125 to 0.125 at 10%.
            await ExecuteAsync(
                connection,
                $"INSERT INTO [engagement].DiscountTiers (Id, DiscountId, ThresholdFrom, ThresholdTo, RewardKind, PercentValue, FixedAmount, TierOrder, CalculationBasis, MinCartons, MaxCartons, RewardScope) VALUES ('{cartonTierId}', '{cartonId}', 0.125, 0.125, N'Percent', 10, NULL, 1, N'Carton', 0.125, 0.125, 0);");
            await ExecuteAsync(
                connection,
                $"INSERT INTO [engagement].DiscountTierProducts (Id, DiscountTierId, ProductId) VALUES ('{Guid.NewGuid()}', '{cartonTierId}', '{cartonProductA}');");
            await ExecuteAsync(
                connection,
                $"INSERT INTO [engagement].DiscountTierProducts (Id, DiscountTierId, ProductId) VALUES ('{Guid.NewGuid()}', '{cartonTierId}', '{cartonProductB}');");
            await ExecuteAsync(
                connection,
                $"INSERT INTO [engagement].DiscountTiers (Id, DiscountId, ThresholdFrom, ThresholdTo, RewardKind, PercentValue, FixedAmount, TierOrder, CalculationBasis, MinQuantity, RewardScope) VALUES ('{pieceTierId}', '{pieceId}', 5, NULL, N'Percent', 10, NULL, 1, N'Unit', 5, 0);");
            await ExecuteAsync(
                connection,
                $"INSERT INTO [engagement].DiscountTierProducts (Id, DiscountTierId, ProductId) VALUES ('{Guid.NewGuid()}', '{pieceTierId}', '{pieceProductId}');");

            await using EngagementSchemeReaderFixture reader = await EngagementSchemeReaderFixture.CreateAsync(dbBuilder.ConnectionString);
            IReadOnlyList<DiscountCandidate> candidates = await reader.Schemes.LoadRunningAsync(
                DateTime.UtcNow,
                excludeRequiresCode: false,
                cancellationToken: TestContext.Current.CancellationToken);

            DiscountCandidate carton = Assert.Single(candidates, x => x.Scheme.Id == cartonId);
            DiscountTier tier = Assert.Single(carton.Tiers);
            Assert.Equal(0.125m, tier.MinCartons);
            Assert.Equal(0.125m, tier.MaxCartons);

            DiscountCandidate piece = Assert.Single(candidates, x => x.Scheme.Id == pieceId);
            Assert.Equal(5, Assert.Single(piece.Tiers).MinQuantity);

            // The loaded carton candidate evaluates with the exact fractional rule.
            var audience = new DiscountAudience(null, new HashSet<Guid>(), new HashSet<Guid>(), null, []);
            Result<DiscountEvaluation> below = DiscountEngine.Evaluate(
                [Line(cartonProductA, 1, 12)], audience, [carton], DateTime.UtcNow);
            Result<DiscountEvaluation> exact = DiscountEngine.Evaluate(
                [Line(cartonProductA, 1, 12), Line(cartonProductB, 1, 24)], audience, [carton], DateTime.UtcNow);
            Result<DiscountEvaluation> above = DiscountEngine.Evaluate(
                [Line(cartonProductA, 2, 12)], audience, [carton], DateTime.UtcNow);
            Assert.True(below.IsSuccess);
            Assert.True(exact.IsSuccess);
            Assert.True(above.IsSuccess);
            Assert.Equal(0, below.Value.DiscountMinorUnits);
            Assert.Equal(2_000, exact.Value.DiscountMinorUnits);
            // Rounding 0.125 cartons to two pieces would incorrectly include 2/12.
            Assert.Equal(0, above.Value.DiscountMinorUnits);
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

    private static DiscountLine Line(Guid productId, int quantity, int piecesPerCarton) =>
        new(Guid.NewGuid(), productId, null, quantity, 10_000, piecesPerCarton, new HashSet<Guid>());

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

    private static async Task InsertDiscountAsync(SqlConnection connection, Guid id, string code)
    {
        await ExecuteAsync(
            connection,
            $"""
            INSERT INTO [engagement].Discounts
                (Id, Name, Code, RequiresCode, Category, ValueKind, Value, MinimumCartAmount,
                 MaximumDiscountAmount, PaymentMethodId, MinimumQuantity, IsExclusive,
                 IsActive, StartsAtUtc, EndsAtUtc, Priority, UsageLimit, UsageCount, ReservedUsageCount,
                 MaximumDiscountedQuantity, DiscountedQuantity, ReservedDiscountedQuantity,
                 OutsourceId, OutsourceProductDiscountGroupId, CreatedAtUtc)
            VALUES
                ('{id}', '{code}', '{code}', 0, 'Volume', 'Percent', 50, 0, 0, NULL, 0, 0,
                 1, NULL, NULL, 1, 0, 0, 0, 0, 0, 0, NULL, NULL, SYSUTCDATETIME());
            """);
    }

    private static async Task ExecuteAsync(SqlConnection connection, string sql)
    {
        // Test-only DDL/DML against a throwaway database; every interpolated value is
        // generated inside this test (GUIDs and fixed literals), never user input.
#pragma warning disable CA2100
        await using var command = new SqlCommand(sql, connection);
#pragma warning restore CA2100
        await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
    }
}
