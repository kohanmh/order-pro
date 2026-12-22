using System.Text.Json;
using Dapper;
using Microsoft.Data.SqlClient;
using OrderPro.Modules.Engagement.Application.Abstractions.Discounts;

namespace OrderPro.Modules.Engagement.IntegrationTests;

/// <summary>
/// Differential SQL Server check of the legacy candidate query versus the
/// grouped replacement. Runs only against a disposable server.
/// </summary>
public sealed class DiscountCandidateParitySqlTests
{
    [Fact]
    public async Task Legacy_and_grouped_candidate_queries_return_the_same_ids_and_order()
    {
        string? server = Environment.GetEnvironmentVariable("ORDERPRO_ENGAGEMENT_TEST_SQLSERVER");
        if (string.IsNullOrWhiteSpace(server))
        {
            Assert.Skip("ORDERPRO_ENGAGEMENT_TEST_SQLSERVER is not set.");
        }

        string database = $"OrderPro_Engagement_Parity_{Guid.NewGuid():N}";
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

            var productA = Guid.NewGuid();
            var productB = Guid.NewGuid();
            var category = Guid.NewGuid();
            var customerCategory = Guid.NewGuid();
            var storeCategory = Guid.NewGuid();
            var vendor = Guid.NewGuid();
            var other = Guid.NewGuid();

            var publicId = Guid.NewGuid();
            var productHit = Guid.NewGuid();
            var productMiss = Guid.NewGuid();
            var categoryHit = Guid.NewGuid();
            var vendorMiss = Guid.NewGuid();
            var futureId = Guid.NewGuid();
            var expiredId = Guid.NewGuid();
            var codedId = Guid.NewGuid();
            var inactiveId = Guid.NewGuid();
            var multiId = Guid.NewGuid();

            var now = new DateTime(2026, 12, 19, 10, 0, 0, DateTimeKind.Utc);
            await InsertDiscountAsync(connection, publicId, "PUB", 20, now.AddDays(-1), now.AddDays(2), true, false);
            await InsertDiscountAsync(connection, productHit, "PH", 10, null, null, true, false);
            await InsertDiscountAsync(connection, productMiss, "PM", 10, null, null, true, false);
            await InsertDiscountAsync(connection, categoryHit, "CH", 9, null, null, true, false);
            await InsertDiscountAsync(connection, vendorMiss, "VM", 8, null, null, true, false);
            await InsertDiscountAsync(connection, futureId, "FU", 30, now.AddDays(2), null, true, false);
            await InsertDiscountAsync(connection, expiredId, "EX", 30, null, now.AddDays(-2), true, false);
            await InsertDiscountAsync(connection, codedId, "CD", 7, null, null, true, true);
            await InsertDiscountAsync(connection, inactiveId, "IN", 40, null, null, false, false);
            await InsertDiscountAsync(connection, multiId, "MU", 10, null, null, true, false);

            await InsertTargetAsync(connection, "DiscountProducts", "ProductId", productHit, productA);
            await InsertTargetAsync(connection, "DiscountProducts", "ProductId", productMiss, other);
            await InsertTargetAsync(connection, "DiscountCatalogCategories", "CategoryId", categoryHit, category);
            await InsertTargetAsync(connection, "DiscountVendors", "VendorId", vendorMiss, other);
            await InsertTargetAsync(connection, "DiscountProducts", "ProductId", multiId, productB);
            await InsertTargetAsync(connection, "DiscountCustomerCategories", "CustomerCategoryId", multiId, customerCategory);
            await InsertTargetAsync(connection, "DiscountStoreCategories", "StoreCategoryId", multiId, storeCategory);
            await InsertTargetAsync(connection, "DiscountVendors", "VendorId", multiId, vendor);

            await AssertParityAsync(
                connection,
                now,
                excludeRequiresCode: false,
                [],
                [],
                [],
                [],
                [],
                filterAudience: false,
                TestContext.Current.CancellationToken);

            Guid[] products = [productA, productB, productA];
            await AssertParityAsync(
                connection,
                now,
                excludeRequiresCode: false,
                products,
                [category],
                [customerCategory],
                [storeCategory],
                [vendor],
                filterAudience: true,
                TestContext.Current.CancellationToken);

            await AssertParityAsync(
                connection,
                now,
                excludeRequiresCode: true,
                [productA],
                [],
                [],
                [],
                [vendor],
                filterAudience: true,
                TestContext.Current.CancellationToken);

            Guid[] pool = [productA, productB, other, category, customerCategory, storeCategory, vendor];
            for (int i = 0; i < 100; i++)
            {
                Guid[] randomProducts = [.. pool.Skip(i % pool.Length).Take((i % 4) + 1)];
                await AssertParityAsync(
                    connection,
                    now,
                    excludeRequiresCode: i % 2 == 0,
                    randomProducts,
                    i % 2 == 0 ? [category] : [],
                    i % 3 == 0 ? [customerCategory] : [],
                    i % 4 == 0 ? [storeCategory] : [],
                    i % 5 == 0 ? [vendor] : [],
                    filterAudience: true,
                    TestContext.Current.CancellationToken);
            }

            Guid[] largeProducts = [.. Enumerable.Range(0, 300).Select(_ => Guid.NewGuid()), productA];
            await AssertParityAsync(
                connection,
                now,
                excludeRequiresCode: true,
                largeProducts,
                [category],
                [customerCategory, customerCategory],
                [storeCategory],
                [vendor, vendor],
                filterAudience: true,
                TestContext.Current.CancellationToken);

            var customerA = Guid.NewGuid();
            var customerB = Guid.NewGuid();
            await InsertCustomerAsync(connection, productHit, customerA);
            await InsertCustomerAsync(connection, categoryHit, customerB);
            await AssertParityAsync(
                connection,
                now,
                excludeRequiresCode: true,
                [productA],
                [category],
                [customerCategory],
                [storeCategory],
                [vendor],
                filterAudience: true,
                TestContext.Current.CancellationToken,
                customerA);
            await AssertParityAsync(
                connection,
                now,
                excludeRequiresCode: true,
                [productA],
                [category],
                [customerCategory],
                [storeCategory],
                [vendor],
                filterAudience: true,
                TestContext.Current.CancellationToken,
                customerId: null);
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

    private static async Task AssertParityAsync(
        SqlConnection connection,
        DateTime now,
        bool excludeRequiresCode,
        Guid[] products,
        Guid[] categories,
        Guid[] customerCategories,
        Guid[] storeCategories,
        Guid[] vendors,
        bool filterAudience,
        CancellationToken cancellationToken,
        Guid? customerId = null)
    {
        Guid customer = customerId is Guid id && id != Guid.Empty ? id : Guid.Empty;
        var args = new
        {
            Now = now,
            ExcludeRequiresCode = excludeRequiresCode ? 1 : 0,
            HasProductScope = products.Length > 0 ? 1 : 0,
            HasCategoryScope = categories.Length > 0 ? 1 : 0,
            HasVendorScope = vendors.Length > 0 ? 1 : 0,
            FilterAudienceCategories = filterAudience ? 1 : 0,
            HasCustomer = customer == Guid.Empty ? 0 : 1,
            CustomerId = customer,
            ProductIdsJson = JsonSerializer.Serialize(products.Distinct()),
            CategoryIdsJson = JsonSerializer.Serialize(categories.Distinct()),
            CustomerCategoryIdsJson = JsonSerializer.Serialize(customerCategories.Distinct()),
            StoreCategoryIdsJson = JsonSerializer.Serialize(storeCategories.Distinct()),
            VendorIdsJson = JsonSerializer.Serialize(vendors.Distinct())
        };

        Guid[] legacy = [.. await connection.QueryAsync<Guid>(
            new CommandDefinition(DiscountCandidateSql.LegacyCandidateSql, args, cancellationToken: cancellationToken))];
        string groupedSql = DiscountCandidateSql.Build(
            products.Length > 0,
            categories.Length > 0,
            filterAudience,
            vendors.Length > 0);
        Guid[] grouped = [.. await connection.QueryAsync<Guid>(
            new CommandDefinition(groupedSql, args, cancellationToken: cancellationToken))];
        grouped = await FilterCustomerAudienceAsync(connection, grouped, customer, cancellationToken);

        Assert.Equal(legacy, grouped);
        Assert.Equal(legacy.Length, legacy.Distinct().Count());
    }

    private static async Task<Guid[]> FilterCustomerAudienceAsync(
        SqlConnection connection,
        Guid[] candidateIds,
        Guid customerId,
        CancellationToken cancellationToken)
    {
        if (candidateIds.Length == 0)
        {
            return [];
        }

        const string sql =
            """
            SELECT dc.DiscountId,
                   MAX(CASE WHEN @HasCustomer = 1 AND dc.CustomerId = @CustomerId THEN 1 ELSE 0 END) AS Matched
            FROM [engagement].DiscountCustomers AS dc
            WHERE dc.DiscountId IN @Ids
            GROUP BY dc.DiscountId;
            """;
        var restricted = new Dictionary<Guid, bool>();
        foreach (Guid[] batch in candidateIds.Chunk(2000))
        {
            IEnumerable<(Guid DiscountId, int Matched)> rows = await connection.QueryAsync<(Guid DiscountId, int Matched)>(
                new CommandDefinition(
                    sql,
                    new
                    {
                        CustomerId = customerId,
                        HasCustomer = customerId == Guid.Empty ? 0 : 1,
                        Ids = batch
                    },
                    cancellationToken: cancellationToken));
            foreach ((Guid discountId, int matched) in rows)
            {
                restricted[discountId] = matched == 1;
            }
        }

        return
        [
            .. candidateIds.Where(id => !restricted.TryGetValue(id, out bool matched) || matched)
        ];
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
                ComboRulesJson nvarchar(max) NULL,
                OutsourceId decimal(18,2) NULL,
                OutsourceProductDiscountGroupId decimal(18,2) NULL,
                ImagePath nvarchar(1000) NULL,
                CreatedAtUtc datetime2 NOT NULL,
                RowVersion rowversion NOT NULL);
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

    private static async Task InsertDiscountAsync(
        SqlConnection connection,
        Guid id,
        string code,
        int priority,
        DateTime? starts,
        DateTime? ends,
        bool active,
        bool requiresCode)
    {
        await using var command = new SqlCommand(
            """
            INSERT INTO [engagement].Discounts
                (Id, Name, Code, RequiresCode, Category, ValueKind, Value, MinimumCartAmount,
                 MaximumDiscountAmount, PaymentMethodId, QuantityUnit, MinimumQuantity, IsExclusive,
                 IsActive, StartsAtUtc, EndsAtUtc, Priority, UsageLimit, UsageCount, ReservedUsageCount,
                 MaximumDiscountedQuantity, DiscountedQuantity, ReservedDiscountedQuantity, CreatedAtUtc)
            VALUES
                (@Id, @Code, @Code, @RequiresCode, 'Cart', 'Percent', 10, 0, 0, NULL, 'Piece', 0, 0,
                 @IsActive, @StartsAtUtc, @EndsAtUtc, @Priority, 0, 0, 0, 0, 0, 0, SYSUTCDATETIME());
            """,
            connection);
        command.Parameters.AddWithValue("@Id", id);
        command.Parameters.AddWithValue("@Code", code);
        command.Parameters.AddWithValue("@RequiresCode", requiresCode);
        command.Parameters.AddWithValue("@IsActive", active);
        command.Parameters.AddWithValue("@StartsAtUtc", starts is DateTime startValue ? startValue : DBNull.Value);
        command.Parameters.AddWithValue("@EndsAtUtc", ends is DateTime endValue ? endValue : DBNull.Value);
        command.Parameters.AddWithValue("@Priority", priority);
        await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
    }

    private static async Task InsertTargetAsync(
        SqlConnection connection,
        string table,
        string column,
        Guid discountId,
        Guid targetId)
    {
        await ExecuteAsync(
            connection,
            table == "DiscountProducts"
                ? $"INSERT INTO [engagement].[DiscountProducts] (Id, DiscountId, ProductId, Quantity) VALUES ('{Guid.NewGuid()}', '{discountId}', '{targetId}', 1);"
                : $"INSERT INTO [engagement].[{table}] (Id, DiscountId, [{column}]) VALUES ('{Guid.NewGuid()}', '{discountId}', '{targetId}');");
    }

    private static async Task InsertCustomerAsync(SqlConnection connection, Guid discountId, Guid customerId)
    {
        await using var command = new SqlCommand(
            """
            INSERT INTO [engagement].DiscountCustomers (Id, DiscountId, CustomerId)
            VALUES (@Id, @DiscountId, @CustomerId);
            """,
            connection);
        command.Parameters.AddWithValue("@Id", Guid.NewGuid());
        command.Parameters.AddWithValue("@DiscountId", discountId);
        command.Parameters.AddWithValue("@CustomerId", customerId);
        await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
    }

    private static async Task ExecuteAsync(SqlConnection connection, string sql)
    {
#pragma warning disable CA2100
        await using var command = new SqlCommand(sql, connection);
#pragma warning restore CA2100
        await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
    }
}
