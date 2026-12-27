using System.Reflection;
using System.Globalization;
using System.Text.Json;
using Dapper;
using Microsoft.Data.SqlClient;

namespace OrderPro.Modules.Catalog.IntegrationTests;

public sealed class FilteredProductCountSqlTests
{
    [Fact]
    public void Storefront_sql_requires_membership_without_changing_shared_filters()
    {
        Type handler = Assembly.Load("OrderPro.Modules.Catalog.Application")
            .GetType("OrderPro.Modules.Catalog.Application.Products.Queries.GetProducts.ProductCatalogSql")
            ?? throw new InvalidOperationException("Catalog handler was not found");
        string publicSql = (string)handler.GetField("BaseSql", BindingFlags.NonPublic | BindingFlags.Static)!
            .GetRawConstantValue()!;
        string storefrontSql = (string)handler.GetField("ScopedBaseSql", BindingFlags.NonPublic | BindingFlags.Static)!
            .GetRawConstantValue()!;

        Assert.StartsWith(publicSql, storefrontSql, StringComparison.Ordinal);
        Assert.DoesNotContain("@StoreBranchProductIds", publicSql, StringComparison.Ordinal);
        Assert.DoesNotContain("@HasStoreBranchProducts", storefrontSql, StringComparison.Ordinal);
        Assert.Contains("WITH (Id uniqueidentifier '$')", storefrontSql, StringComparison.Ordinal);
        Assert.Contains("@ApplyAudience", storefrontSql, StringComparison.Ordinal);
        Assert.Contains("@HasVisitorProducts", storefrontSql, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Candidate_count_matches_filtered_sql_pages_with_duplicate_names_and_audience()
    {
        string? configured = Environment.GetEnvironmentVariable("ORDERPRO_CATALOG_COUNT_TEST_SQLSERVER");
        if (string.IsNullOrWhiteSpace(configured))
        {
            Assert.Skip("ORDERPRO_CATALOG_COUNT_TEST_SQLSERVER is not set. This check needs a local SQL Server.");
        }

        var masterBuilder = new SqlConnectionStringBuilder(configured) { InitialCatalog = "master" };
        string databaseName = $"OrderPro_Catalog_Count_Test_{Guid.NewGuid():N}";
        var testBuilder = new SqlConnectionStringBuilder(masterBuilder.ConnectionString)
        {
            InitialCatalog = databaseName
        };
        await using var master = new SqlConnection(masterBuilder.ConnectionString);
        await master.OpenAsync(TestContext.Current.CancellationToken);
        await master.ExecuteAsync($"CREATE DATABASE [{databaseName}]");
        try
        {
            await using var db = new SqlConnection(testBuilder.ConnectionString);
            await db.OpenAsync(TestContext.Current.CancellationToken);
            await db.ExecuteAsync("CREATE SCHEMA [catalog]");
            await db.ExecuteAsync(
                """
                CREATE TABLE [catalog].Products (
                    Id uniqueidentifier NOT NULL PRIMARY KEY, Name nvarchar(100) NOT NULL,
                    Sku nvarchar(40) NOT NULL, Barcode nvarchar(40) NOT NULL,
                    SearchName nvarchar(100) NOT NULL, BrandId uniqueidentifier NULL, VendorID uniqueidentifier NULL,
                    BasePrice decimal(18,2) NOT NULL, IsActive bit NOT NULL);
                CREATE TABLE [catalog].Brands (
                    Id uniqueidentifier NOT NULL PRIMARY KEY, Name nvarchar(100) NOT NULL,
                    SearchName nvarchar(100) NOT NULL, Slug nvarchar(100) NOT NULL, IsActive bit NOT NULL);
                CREATE TABLE [catalog].Categories (
                    Id uniqueidentifier NOT NULL PRIMARY KEY, Name nvarchar(100) NOT NULL,
                    SearchName nvarchar(100) NOT NULL, IsActive bit NOT NULL);
                CREATE TABLE [catalog].ProductCategories (
                    ProductId uniqueidentifier NOT NULL, CategoryId uniqueidentifier NOT NULL);
                CREATE TABLE [catalog].ProductAudienceRestrictions (
                    ProductId uniqueidentifier NOT NULL, Kind nvarchar(40) NOT NULL,
                    AudienceId uniqueidentifier NOT NULL);
                """);

            var root = Guid.NewGuid();
            var child = Guid.NewGuid();
            var customerCategory = Guid.NewGuid();
            var otherCustomerCategory = Guid.NewGuid();
            Guid[] ids = [.. Enumerable.Range(0, 7).Select(_ => Guid.NewGuid())];
            await db.ExecuteAsync(
                "INSERT INTO [catalog].Categories (Id, Name, SearchName, IsActive) VALUES (@Id, 'Category', 'category', 1)",
                new[] { new { Id = root }, new { Id = child } });
            for (int index = 0; index < ids.Length; index++)
            {
                await db.ExecuteAsync(
                    "INSERT INTO [catalog].Products (Id, Name, Sku, Barcode, SearchName, BasePrice, IsActive) VALUES (@Id, @Name, @Sku, '', @Name, @Price, @Active)",
                    new { Id = ids[index], Name = index < 3 ? "Same" : $"Other{index}",
                        Sku = index.ToString(CultureInfo.InvariantCulture), Price = 100 + index, Active = index != 6 });
                await db.ExecuteAsync(
                    "INSERT INTO [catalog].ProductCategories (ProductId, CategoryId) VALUES (@Id, @CategoryId)",
                    new { Id = ids[index], CategoryId = index == 5 ? Guid.NewGuid() : child });
            }
            await db.ExecuteAsync(
                "INSERT INTO [catalog].ProductAudienceRestrictions (ProductId, Kind, AudienceId) VALUES (@Id, 'CustomerCategory', @AudienceId)",
                new[] { new { Id = ids[3], AudienceId = customerCategory },
                    new { Id = ids[4], AudienceId = otherCustomerCategory } });
            var vendorId = Guid.NewGuid();
            await db.ExecuteAsync(
                "UPDATE [catalog].Products SET VendorID = @VendorId",
                new { VendorId = vendorId });

            string baseSql = Assembly.Load("OrderPro.Modules.Catalog.Application")
                .GetType("OrderPro.Modules.Catalog.Application.Products.Queries.GetProducts.ProductCatalogSql")?
                .GetField("BaseSql", BindingFlags.NonPublic | BindingFlags.Static)?
                .GetRawConstantValue() as string ?? throw new InvalidOperationException("Catalog query SQL was not found");
            string scopedSql = Assembly.Load("OrderPro.Modules.Catalog.Application")
                .GetType("OrderPro.Modules.Catalog.Application.Products.Queries.GetProducts.ProductCatalogSql")?
                .GetField("ScopedBaseSql", BindingFlags.NonPublic | BindingFlags.Static)?
                .GetRawConstantValue() as string ?? throw new InvalidOperationException("Scoped catalog SQL was not found");
            var parameters = new
            {
                HasSearch = 0, SkuPrefix = "", BarcodePrefix = "", Normalized = "", RawTerm = "",
                UseContains = 0, HasCategory = 1, CategoryIds = JsonSerializer.Serialize(new[] { root, child }),
                HasBrandIds = 0, BrandIds = "[]", HasVendorIds = 0, VendorIds = "[]",
                HasSection = 0, SectionProductIds = "[]",
                HasDiscountedSection = 0, DiscountedProductIds = "[]",
                HasStoreBranchProducts = 0, StoreBranchProductIds = "[]",
                HasVisitorProducts = 0, VisitorProductIds = "[]", ApplyAudience = 1,
                CustomerCategoryIds = JsonSerializer.Serialize(new[] { customerCategory }),
                StoreCategoryIds = "[]"
            };
            Guid[] candidates = (await db.QueryAsync<Guid>("SELECT p.Id " + baseSql, parameters)).ToArray();
            Assert.Equal(4, candidates.Length);

            HashSet<Guid> candidateSet = [.. candidates];
            Guid[] eligible = [.. new[] { ids[0], ids[1], ids[1], ids[3], ids[4], ids[5], ids[6] }
                .Where(candidateSet.Contains).Distinct()];
            Assert.Equal(3, eligible.Length);
            var scoped = new DynamicParameters(parameters);
            scoped.Add("StoreBranchProductIds", JsonSerializer.Serialize(eligible));
            int sqlCount = await db.ExecuteScalarAsync<int>("SELECT COUNT(*) " + scopedSql, scoped);
            Assert.Equal(sqlCount, eligible.Length);

            string pageSql = "SELECT p.Id " + scopedSql +
                " ORDER BY p.Name ASC, p.Id ASC OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY";
            Guid[] all = (await db.QueryAsync<Guid>("SELECT p.Id " + scopedSql + " ORDER BY p.Name ASC, p.Id ASC", scoped)).ToArray();
            for (int page = 0; page < 4; page++)
            {
                scoped.Add("Offset", page * 2);
                scoped.Add("PageSize", 2);
                Guid[] actual = (await db.QueryAsync<Guid>(pageSql, scoped)).ToArray();
                Assert.Equal(all.Skip(page * 2).Take(2), actual);
            }

            Guid[] byPrice = (await db.QueryAsync<Guid>(
                "SELECT p.Id " + scopedSql + " ORDER BY p.BasePrice DESC, p.Name ASC, p.Id ASC", scoped)).ToArray();
            Assert.Equal([ids[3], ids[1], ids[0]], byPrice);

            scoped.Add("StoreBranchProductIds", "[]");
            Assert.Equal(0, await db.ExecuteScalarAsync<int>("SELECT COUNT(*) " + scopedSql, scoped));
            scoped.Add("HasCategory", 1);
            scoped.Add("CategoryIds", "[]");
            Assert.Equal(0, await db.ExecuteScalarAsync<int>("SELECT COUNT(*) " + baseSql, scoped));
        }
        finally
        {
            SqlConnection.ClearAllPools();
            await master.ExecuteAsync($"ALTER DATABASE [{databaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE");
            await master.ExecuteAsync($"DROP DATABASE [{databaseName}]");
        }
    }

    [Fact]
    public async Task Brand_filter_matches_one_or_many_active_brands_within_the_category()
    {
        string? configured = Environment.GetEnvironmentVariable("ORDERPRO_CATALOG_COUNT_TEST_SQLSERVER");
        if (string.IsNullOrWhiteSpace(configured))
        {
            Assert.Skip("ORDERPRO_CATALOG_COUNT_TEST_SQLSERVER is not set. This check needs a local SQL Server.");
        }

        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        var masterBuilder = new SqlConnectionStringBuilder(configured) { InitialCatalog = "master" };
        string databaseName = $"OrderPro_Catalog_Brand_Test_{Guid.NewGuid():N}";
        var testBuilder = new SqlConnectionStringBuilder(masterBuilder.ConnectionString)
        {
            InitialCatalog = databaseName
        };
        await using var master = new SqlConnection(masterBuilder.ConnectionString);
        await master.OpenAsync(cancellationToken);
        await master.ExecuteAsync($"CREATE DATABASE [{databaseName}]");
        try
        {
            await using var db = new SqlConnection(testBuilder.ConnectionString);
            await db.OpenAsync(cancellationToken);
            await db.ExecuteAsync("CREATE SCHEMA [catalog]");
            await db.ExecuteAsync(
                """
                CREATE TABLE [catalog].Products (
                    Id uniqueidentifier NOT NULL PRIMARY KEY, Name nvarchar(100) NOT NULL,
                    Sku nvarchar(40) NOT NULL, Barcode nvarchar(40) NOT NULL,
                    SearchName nvarchar(100) NOT NULL, BrandId uniqueidentifier NULL, VendorID uniqueidentifier NULL,
                    BasePrice decimal(18,2) NOT NULL, IsActive bit NOT NULL);
                CREATE TABLE [catalog].Brands (
                    Id uniqueidentifier NOT NULL PRIMARY KEY, Name nvarchar(100) NOT NULL,
                    SearchName nvarchar(100) NOT NULL, Slug nvarchar(100) NOT NULL, IsActive bit NOT NULL);
                CREATE TABLE [catalog].Categories (
                    Id uniqueidentifier NOT NULL PRIMARY KEY, Name nvarchar(100) NOT NULL,
                    SearchName nvarchar(100) NOT NULL, IsActive bit NOT NULL);
                CREATE TABLE [catalog].ProductCategories (
                    ProductId uniqueidentifier NOT NULL, CategoryId uniqueidentifier NOT NULL);
                CREATE TABLE [catalog].ProductAudienceRestrictions (
                    ProductId uniqueidentifier NOT NULL, Kind nvarchar(40) NOT NULL,
                    AudienceId uniqueidentifier NOT NULL);
                """);

            var brandA = Guid.NewGuid();
            var brandB = Guid.NewGuid();
            var brandOff = Guid.NewGuid();
            var vendorA = Guid.NewGuid();
            var vendorB = Guid.NewGuid();
            var vendorC = Guid.NewGuid();
            var category = Guid.NewGuid();
            var otherCategory = Guid.NewGuid();
            var inCatA = Guid.NewGuid();
            var inCatB = Guid.NewGuid();
            var inCatOff = Guid.NewGuid();
            var inCatNoBrand = Guid.NewGuid();
            var otherCatA = Guid.NewGuid();
            var inactiveA = Guid.NewGuid();
            await db.ExecuteAsync(
                "INSERT INTO [catalog].Brands (Id, Name, SearchName, Slug, IsActive) VALUES (@Id, @Name, @Name, @Slug, @Active)",
                new[]
                {
                    new { Id = brandA, Name = "Brand A", Slug = "brand-a", Active = true },
                    new { Id = brandB, Name = "Brand B", Slug = "brand-b", Active = true },
                    new { Id = brandOff, Name = "Brand Off", Slug = "brand-off", Active = false }
                });
            await db.ExecuteAsync(
                "INSERT INTO [catalog].Categories (Id, Name, SearchName, IsActive) VALUES (@Id, 'Category', 'category', 1)",
                new[] { new { Id = category }, new { Id = otherCategory } });
            var products = new[]
            {
                new { Id = inCatA, BrandId = (Guid?)brandA, CategoryId = category, Active = true },
                new { Id = inCatB, BrandId = (Guid?)brandB, CategoryId = category, Active = true },
                new { Id = inCatOff, BrandId = (Guid?)brandOff, CategoryId = category, Active = true },
                new { Id = inCatNoBrand, BrandId = (Guid?)null, CategoryId = category, Active = true },
                new { Id = otherCatA, BrandId = (Guid?)brandA, CategoryId = otherCategory, Active = true },
                new { Id = inactiveA, BrandId = (Guid?)brandA, CategoryId = category, Active = false }
            };
            foreach (var product in products)
            {
                await db.ExecuteAsync(
                    "INSERT INTO [catalog].Products (Id, Name, Sku, Barcode, SearchName, BrandId, BasePrice, IsActive) VALUES (@Id, 'P', 'S', '', 'p', @BrandId, 100, @Active)",
                    product);
                await db.ExecuteAsync(
                    "INSERT INTO [catalog].ProductCategories (ProductId, CategoryId) VALUES (@Id, @CategoryId)",
                    product);
            }
            await db.ExecuteAsync(
                "UPDATE [catalog].Products SET VendorID = @VendorId WHERE Id IN @ProductIds",
                new[]
                {
                    new { VendorId = vendorA, ProductIds = new[] { inCatA, inCatNoBrand } },
                    new { VendorId = vendorB, ProductIds = new[] { inCatB, inCatOff } },
                    new { VendorId = vendorC, ProductIds = new[] { otherCatA } }
                });
            // Products without a distributor are excluded even when no vendor filter is selected.

            string baseSql = Assembly.Load("OrderPro.Modules.Catalog.Application")
                .GetType("OrderPro.Modules.Catalog.Application.Products.Queries.GetProducts.ProductCatalogSql")?
                .GetField("BaseSql", BindingFlags.NonPublic | BindingFlags.Static)?
                .GetRawConstantValue() as string ?? throw new InvalidOperationException("Catalog query SQL was not found");

            DynamicParameters Parameters(Guid[] brandIds, bool withCategory = true) => new(new
            {
                HasSearch = 0,
                SkuPrefix = "",
                BarcodePrefix = "",
                Normalized = "",
                RawTerm = "",
                UseContains = 0,
                HasCategory = withCategory ? 1 : 0,
                CategoryIds = JsonSerializer.Serialize(new[] { category }),
                HasBrandIds = brandIds.Length > 0 ? 1 : 0,
                BrandIds = JsonSerializer.Serialize(brandIds),
                HasVendorIds = 0,
                VendorIds = "[]",
                HasSection = 0,
                SectionProductIds = "[]",
                HasDiscountedSection = 0,
                DiscountedProductIds = "[]",
                HasStoreBranchProducts = 0,
                StoreBranchProductIds = "[]",
                HasVisitorProducts = 0,
                VisitorProductIds = "[]",
                ApplyAudience = 0,
                CustomerCategoryIds = "[]",
                StoreCategoryIds = "[]"
            });

            async Task<Guid[]> FilteredIds(Guid[] brandIds)
            {
                DynamicParameters parameters = Parameters(brandIds);
                parameters.Add("Offset", 0);
                parameters.Add("PageSize", 25);
                return (await db.QueryAsync<Guid>(
                    "SELECT p.Id " + baseSql + " ORDER BY p.Id ASC OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY",
                    parameters)).ToArray();
            }

            Assert.Equal([inCatA], await FilteredIds([brandA]));
            // Multiple brands: brand A OR brand B inside the same category.
            Assert.Equal(
                new[] { inCatA, inCatB }.Order().ToArray(),
                (await FilteredIds([brandA, brandB])).Order().ToArray());
            // An unknown ID does not disable the known brand filter.
            Assert.Equal([inCatA], await FilteredIds([brandA, Guid.NewGuid()]));
            // Inactive brand and fully unknown selection return an empty filter.
            Assert.Empty(await FilteredIds([brandOff]));
            Assert.Empty(await FilteredIds([Guid.NewGuid()]));
            // Without a brand filter, unbranded and inactive-brand products stay visible.
            Assert.Equal(
                new[] { inCatA, inCatB, inCatOff, inCatNoBrand }.Order().ToArray(),
                (await FilteredIds([])).Order().ToArray());

            DynamicParameters section = Parameters([brandA, brandB], withCategory: false);
            section.Add("HasVendorIds", 1);
            section.Add("VendorIds", JsonSerializer.Serialize(new[] { vendorA, vendorB }));
            section.Add("HasSection", 1);
            section.Add("SectionProductIds", JsonSerializer.Serialize(new[] { inCatA, inCatB, inCatNoBrand, otherCatA }));
            Guid[] sectionIds = (await db.QueryAsync<Guid>("SELECT p.Id " + baseSql, section)).ToArray();
            Assert.Equal(new[] { inCatA, inCatB }.Order(), sectionIds.Order());
            Assert.Equal(2, await db.ExecuteScalarAsync<int>("SELECT COUNT(*) " + baseSql, section));

            // totalCount and paging agree with the multi-brand filtered set.
            DynamicParameters multi = Parameters([brandA, brandB]);
            int totalCount = await db.ExecuteScalarAsync<int>("SELECT COUNT(*) " + baseSql, multi);
            Assert.Equal(2, totalCount);
            multi.Add("Offset", 1);
            multi.Add("PageSize", 1);
            Guid[] secondPage = (await db.QueryAsync<Guid>(
                "SELECT p.Id " + baseSql + " ORDER BY p.Id ASC OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY",
                multi)).ToArray();
            Assert.Single(secondPage);
            Assert.Contains(secondPage[0], new[] { inCatA, inCatB });

            DynamicParameters discountedOff = Parameters([]);
            Assert.True(await db.ExecuteScalarAsync<int>("SELECT COUNT(*) " + baseSql, discountedOff) > 0);

            DynamicParameters discountedEmpty = Parameters([]);
            discountedEmpty.Add("HasDiscountedSection", 1);
            discountedEmpty.Add("DiscountedProductIds", "[]");
            Assert.Equal(0, await db.ExecuteScalarAsync<int>("SELECT COUNT(*) " + baseSql, discountedEmpty));

            DynamicParameters discounted = Parameters([brandA, brandB]);
            discounted.Add("HasDiscountedSection", 1);
            discounted.Add("DiscountedProductIds", JsonSerializer.Serialize(new[] { inCatA }));
            discounted.Add("HasVendorIds", 1);
            discounted.Add("VendorIds", JsonSerializer.Serialize(new[] { vendorA, vendorB }));
            Guid[] discountedIds = (await db.QueryAsync<Guid>(
                "SELECT p.Id " + baseSql + " ORDER BY p.Id ASC", discounted)).ToArray();
            Assert.Equal([inCatA], discountedIds);
            Assert.Equal(1, await db.ExecuteScalarAsync<int>("SELECT COUNT(*) " + baseSql, discounted));
        }
        finally
        {
            SqlConnection.ClearAllPools();
            await master.ExecuteAsync($"ALTER DATABASE [{databaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE");
            await master.ExecuteAsync($"DROP DATABASE [{databaseName}]");
        }
    }
}
