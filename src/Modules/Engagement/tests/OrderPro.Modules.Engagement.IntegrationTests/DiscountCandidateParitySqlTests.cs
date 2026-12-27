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
            var volumeHit = Guid.NewGuid();
            var volumeMiss = Guid.NewGuid();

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
            await InsertDiscountAsync(connection, volumeHit, "VH", 11, null, null, true, false, "Volume");
            await InsertDiscountAsync(connection, volumeMiss, "VMISS", 11, null, null, true, false, "Volume");
            var volumeHitTier = Guid.NewGuid();
            var volumeMissTier = Guid.NewGuid();
            await ExecuteAsync(
                connection,
                $"INSERT INTO [engagement].DiscountTiers (Id, DiscountId, TierOrder, CalculationBasis) VALUES ('{volumeHitTier}', '{volumeHit}', 1, N'Unit');");
            await ExecuteAsync(
                connection,
                $"INSERT INTO [engagement].DiscountTierProducts (Id, DiscountTierId, ProductId) VALUES ('{Guid.NewGuid()}', '{volumeHitTier}', '{productA}');");
            await ExecuteAsync(
                connection,
                $"INSERT INTO [engagement].DiscountTiers (Id, DiscountId, TierOrder, CalculationBasis) VALUES ('{volumeMissTier}', '{volumeMiss}', 1, N'Carton');");
            await ExecuteAsync(
                connection,
                $"INSERT INTO [engagement].DiscountTierProducts (Id, DiscountTierId, ProductId) VALUES ('{Guid.NewGuid()}', '{volumeMissTier}', '{other}');");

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

        Guid[] expected = await ExpectedCandidateIdsAsync(
            connection,
            now,
            excludeRequiresCode,
            products,
            categories,
            customerCategories,
            storeCategories,
            vendors,
            filterAudience,
            customer,
            cancellationToken);
        string groupedSql = DiscountCandidateSql.Build(
            products.Length > 0,
            categories.Length > 0,
            filterAudience,
            vendors.Length > 0,
            hasCustomer: customer != Guid.Empty);
        DiscountCandidateSelectionRow[] groupedRows = [.. await connection.QueryAsync<DiscountCandidateSelectionRow>(
            new CommandDefinition(groupedSql, args, cancellationToken: cancellationToken))];
        Guid[] grouped = [.. groupedRows.Select(row => row.DiscountId)];

        Assert.Equal(expected, grouped);
        Assert.Equal(grouped.Length, grouped.Distinct().Count());
        foreach (DiscountCandidateSelectionRow row in groupedRows)
        {
            bool restricted = await connection.ExecuteScalarAsync<int>(
                new CommandDefinition(
                    "SELECT CASE WHEN EXISTS (SELECT 1 FROM [engagement].DiscountCustomers WHERE DiscountId = @Id) THEN 1 ELSE 0 END;",
                    new { Id = row.DiscountId },
                    cancellationToken: cancellationToken)) == 1;
            Assert.Equal(restricted, row.HasCustomerRestrictions);
            if (restricted)
            {
                Assert.NotEqual(Guid.Empty, customer);
            }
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
            CREATE TABLE [engagement].DiscountTiers (
                Id uniqueidentifier NOT NULL PRIMARY KEY,
                DiscountId uniqueidentifier NOT NULL,
                TierOrder int NOT NULL,
                CalculationBasis nvarchar(10) NOT NULL);
            CREATE TABLE [engagement].DiscountTierProducts (
                Id uniqueidentifier NOT NULL PRIMARY KEY,
                DiscountTierId uniqueidentifier NOT NULL,
                ProductId uniqueidentifier NOT NULL);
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
        bool requiresCode,
        string category = "Cart")
    {
        await using var command = new SqlCommand(
            """
            INSERT INTO [engagement].Discounts
                (Id, Name, Code, RequiresCode, Category, ValueKind, Value, MinimumCartAmount,
                 MaximumDiscountAmount, PaymentMethodId, QuantityUnit, MinimumQuantity, IsExclusive,
                 IsActive, StartsAtUtc, EndsAtUtc, Priority, UsageLimit, UsageCount, ReservedUsageCount,
                 MaximumDiscountedQuantity, DiscountedQuantity, ReservedDiscountedQuantity, CreatedAtUtc)
            VALUES
                (@Id, @Code, @Code, @RequiresCode, @Category, 'Percent', 10, 0, 0, NULL, 'Piece', 0, 0,
                 @IsActive, @StartsAtUtc, @EndsAtUtc, @Priority, 0, 0, 0, 0, 0, 0, SYSUTCDATETIME());
            """,
            connection);
        command.Parameters.AddWithValue("@Id", id);
        command.Parameters.AddWithValue("@Code", code);
        command.Parameters.AddWithValue("@RequiresCode", requiresCode);
        command.Parameters.AddWithValue("@Category", category);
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

    private static async Task<Guid[]> ExpectedCandidateIdsAsync(
        SqlConnection connection,
        DateTime now,
        bool excludeRequiresCode,
        Guid[] products,
        Guid[] categories,
        Guid[] customerCategories,
        Guid[] storeCategories,
        Guid[] vendors,
        bool filterAudience,
        Guid customer,
        CancellationToken cancellationToken)
    {
        DiscountOracleRow[] discounts = [.. await connection.QueryAsync<DiscountOracleRow>(
            new CommandDefinition(
                """
                SELECT Id, Category, RequiresCode, IsActive, StartsAtUtc, EndsAtUtc, Priority
                FROM [engagement].Discounts
                """,
                cancellationToken: cancellationToken))];
        HashSet<Guid> productSet = [.. products];
        HashSet<Guid> categorySet = [.. categories];
        HashSet<Guid> customerCategorySet = [.. customerCategories];
        HashSet<Guid> storeCategorySet = [.. storeCategories];
        HashSet<Guid> vendorSet = [.. vendors];

        async Task<HashSet<Guid>> Targets(string table, string column, Guid discountId)
        {
            Guid[] ids = [.. await connection.QueryAsync<Guid>(
                new CommandDefinition(
                    $"SELECT [{column}] FROM [engagement].[{table}] WHERE DiscountId = @Id",
                    new { Id = discountId },
                    cancellationToken: cancellationToken))];
            return [.. ids];
        }

        var matched = new List<(int Priority, Guid Id)>();
        foreach (DiscountOracleRow discount in discounts)
        {
            if (!discount.IsActive)
            {
                continue;
            }

            if (excludeRequiresCode && discount.RequiresCode)
            {
                continue;
            }

            if (discount.StartsAtUtc is DateTime start && start > now)
            {
                continue;
            }

            if (discount.EndsAtUtc is DateTime end && end < now)
            {
                continue;
            }

            if (products.Length > 0)
            {
                if (string.Equals(discount.Category, "Volume", StringComparison.OrdinalIgnoreCase))
                {
                    Guid[] tierProducts = [.. await connection.QueryAsync<Guid>(
                        new CommandDefinition(
                            """
                            SELECT tp.ProductId
                            FROM [engagement].DiscountTiers AS t
                            INNER JOIN [engagement].DiscountTierProducts AS tp ON tp.DiscountTierId = t.Id
                            WHERE t.DiscountId = @Id
                            """,
                            new { discount.Id },
                            cancellationToken: cancellationToken))];
                    if (!tierProducts.Any(productSet.Contains))
                    {
                        continue;
                    }
                }
                else
                {
                    HashSet<Guid> targeted = await Targets("DiscountProducts", "ProductId", discount.Id);
                    if (targeted.Count > 0 && !targeted.Overlaps(productSet))
                    {
                        continue;
                    }
                }
            }

            if (categories.Length > 0)
            {
                HashSet<Guid> targeted = await Targets("DiscountCatalogCategories", "CategoryId", discount.Id);
                if (targeted.Count > 0 && !targeted.Overlaps(categorySet))
                {
                    continue;
                }
            }

            if (filterAudience)
            {
                HashSet<Guid> customerCats = await Targets("DiscountCustomerCategories", "CustomerCategoryId", discount.Id);
                if (customerCats.Count > 0 && !customerCats.Overlaps(customerCategorySet))
                {
                    continue;
                }

                HashSet<Guid> storeCats = await Targets("DiscountStoreCategories", "StoreCategoryId", discount.Id);
                if (storeCats.Count > 0 && !storeCats.Overlaps(storeCategorySet))
                {
                    continue;
                }
            }

            if (vendors.Length > 0)
            {
                HashSet<Guid> targeted = await Targets("DiscountVendors", "VendorId", discount.Id);
                if (targeted.Count > 0 && !targeted.Overlaps(vendorSet))
                {
                    continue;
                }
            }

            HashSet<Guid> customers = await Targets("DiscountCustomers", "CustomerId", discount.Id);
            if (customers.Count > 0 && (customer == Guid.Empty || !customers.Contains(customer)))
            {
                continue;
            }

            matched.Add((discount.Priority, discount.Id));
        }

        return [.. matched.OrderByDescending(row => row.Priority).ThenBy(row => row.Id).Select(row => row.Id)];
    }

    private sealed record DiscountOracleRow(
        Guid Id,
        string Category,
        bool RequiresCode,
        bool IsActive,
        DateTime? StartsAtUtc,
        DateTime? EndsAtUtc,
        int Priority);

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
