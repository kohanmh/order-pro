using Microsoft.Data.SqlClient;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Discounts;
using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Domain.Discounts.DiscountTiers;

namespace OrderPro.Modules.Engagement.IntegrationTests;

/// <summary>
/// Real-SQL check that the scheme loader carries fractional carton tier bounds and
/// the quantity unit end to end. Runs only when ORDERPRO_ENGAGEMENT_TEST_SQLSERVER
/// points at a disposable SQL Server; the database it creates is dropped afterwards.
/// The DDL mirrors the AddCartonVolumeDiscountTierFractions migration columns.
/// </summary>
public sealed class CartonTierLoadingSqlTests
{
    [Fact]
    public async Task Loader_reads_fraction_bounds_units_and_legacy_box_rows()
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
            var boxId = Guid.NewGuid();
            await InsertDiscountAsync(connection, cartonId, "CARTON10", "Carton");
            await InsertDiscountAsync(connection, pieceId, "PIECE10", "Piece");
            await InsertDiscountAsync(connection, boxId, "BOX10", "Box");
            // Box tier (legacy Carton wire): 1/5 to 1/2 at 10%; integers stay 0.
            await ExecuteAsync(
                connection,
                $"INSERT INTO [engagement].DiscountTiers (Id, DiscountId, MinQuantity, MaxQuantity, MinAmount, MaxAmount, Value, MinQuantityNumerator, MinQuantityDenominator, MaxQuantityNumerator, MaxQuantityDenominator) VALUES ('{Guid.NewGuid()}', '{cartonId}', 0, 0, 0, 0, 10, 1, 5, 1, 2);");
            await ExecuteAsync(
                connection,
                $"INSERT INTO [engagement].DiscountTiers (Id, DiscountId, MinQuantity, MaxQuantity, MinAmount, MaxAmount, Value, MinQuantityNumerator, MinQuantityDenominator, MaxQuantityNumerator, MaxQuantityDenominator) VALUES ('{Guid.NewGuid()}', '{pieceId}', 5, 0, 0, 0, 10, NULL, NULL, NULL, NULL);");
            await ExecuteAsync(
                connection,
                $"INSERT INTO [engagement].DiscountTiers (Id, DiscountId, MinQuantity, MaxQuantity, MinAmount, MaxAmount, Value, MinQuantityNumerator, MinQuantityDenominator, MaxQuantityNumerator, MaxQuantityDenominator) VALUES ('{Guid.NewGuid()}', '{boxId}', 0, 0, 0, 0, 10, 1, 5, NULL, NULL);");

            IReadOnlyList<DiscountCandidate> candidates = await DiscountSchemeLoader.LoadRunningAsync(
                connection,
                DateTime.UtcNow,
                excludeRequiresCode: false,
                cancellationToken: TestContext.Current.CancellationToken);

            DiscountCandidate carton = Assert.Single(candidates, x => x.Scheme.Id == cartonId);
            Assert.Equal(DiscountQuantityUnit.Box, carton.Scheme.QuantityUnit);
            DiscountTier tier = Assert.Single(carton.Tiers);
            Assert.Equal(1, tier.MinQuantityFraction!.Value.Numerator);
            Assert.Equal(5, tier.MinQuantityFraction.Value.Denominator);
            Assert.Equal(1, tier.MaxQuantityFraction!.Value.Numerator);
            Assert.Equal(2, tier.MaxQuantityFraction.Value.Denominator);

            DiscountCandidate piece = Assert.Single(candidates, x => x.Scheme.Id == pieceId);
            Assert.Equal(DiscountQuantityUnit.Piece, piece.Scheme.QuantityUnit);
            Assert.Null(Assert.Single(piece.Tiers).MinQuantityFraction);

            DiscountCandidate box = Assert.Single(candidates, x => x.Scheme.Id == boxId);
            Assert.Equal(DiscountQuantityUnit.Box, box.Scheme.QuantityUnit);

            // The loaded carton candidate evaluates with the exact fractional rule.
            var audience = new DiscountAudience(null, new HashSet<Guid>(), new HashSet<Guid>(), null, []);
            Result<DiscountEvaluation> two = DiscountEngine.Evaluate(
                [Line(2, 12)], audience, [carton], DateTime.UtcNow);
            Result<DiscountEvaluation> three = DiscountEngine.Evaluate(
                [Line(3, 12)], audience, [carton], DateTime.UtcNow);
            Assert.True(two.IsSuccess);
            Assert.True(three.IsSuccess);
            Assert.Equal(0, two.Value.DiscountMinorUnits);
            Assert.Equal(3_000, three.Value.DiscountMinorUnits);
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

    private static DiscountLine Line(int quantity, int piecesPerCarton) =>
        new(Guid.NewGuid(), Guid.NewGuid(), null, quantity, 10_000, piecesPerCarton, new HashSet<Guid>());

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
                QuantityUnit nvarchar(10) NOT NULL,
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
                OutsourceId decimal(18,2) NULL,
                OutsourceProductDiscountGroupId decimal(18,2) NULL,
                CreatedAtUtc datetime2 NOT NULL,
                RowVersion rowversion NOT NULL);
            CREATE TABLE [engagement].DiscountTiers (
                Id uniqueidentifier NOT NULL PRIMARY KEY,
                DiscountId uniqueidentifier NOT NULL,
                MinQuantity int NOT NULL,
                MaxQuantity int NOT NULL,
                MinAmount decimal(18,2) NOT NULL,
                MaxAmount decimal(18,2) NOT NULL,
                Value decimal(18,2) NOT NULL,
                MinQuantityNumerator bigint NULL,
                MinQuantityDenominator bigint NULL,
                MaxQuantityNumerator bigint NULL,
                MaxQuantityDenominator bigint NULL);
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

    private static async Task InsertDiscountAsync(SqlConnection connection, Guid id, string code, string unit)
    {
        await ExecuteAsync(
            connection,
            $"""
            INSERT INTO [engagement].Discounts
                (Id, Name, Code, RequiresCode, Category, ValueKind, Value, MinimumCartAmount,
                 MaximumDiscountAmount, PaymentMethodId, QuantityUnit, MinimumQuantity, IsExclusive,
                 IsActive, StartsAtUtc, EndsAtUtc, Priority, UsageLimit, UsageCount, ReservedUsageCount,
                 MaximumDiscountedQuantity, DiscountedQuantity, ReservedDiscountedQuantity,
                 OutsourceId, OutsourceProductDiscountGroupId, CreatedAtUtc)
            VALUES
                ('{id}', '{code}', '{code}', 0, 'Volume', 'Percent', 50, 0, 0, NULL, '{unit}', 0, 0,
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
