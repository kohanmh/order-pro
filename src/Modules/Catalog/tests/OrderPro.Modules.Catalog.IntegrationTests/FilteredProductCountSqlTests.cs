using System.Reflection;
using System.Globalization;
using System.Text.Json;
using Dapper;
using Microsoft.Data.SqlClient;

namespace OrderPro.Modules.Catalog.IntegrationTests;

public sealed class FilteredProductCountSqlTests
{
    [Fact]
    public async Task Candidate_count_matches_filtered_sql_pages_with_duplicate_names_and_audience()
    {
        string? configured = Environment.GetEnvironmentVariable("ORDERPRO_CATALOG_COUNT_TEST_SQLSERVER");
        if (string.IsNullOrWhiteSpace(configured))
        {
            return;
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
                    SearchName nvarchar(100) NOT NULL, BrandId uniqueidentifier NULL,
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

            string baseSql = Assembly.Load("OrderPro.Modules.Catalog.Application")
                .GetType("OrderPro.Modules.Catalog.Application.Products.Queries.GetProducts.GetProductsQueryHandler")?
                .GetField("BaseSql", BindingFlags.NonPublic | BindingFlags.Static)?
                .GetRawConstantValue() as string ?? throw new InvalidOperationException("Catalog query SQL was not found");
            var parameters = new
            {
                HasSearch = 0, SkuPrefix = "", BarcodePrefix = "", Normalized = "", RawTerm = "",
                UseContains = 0, HasCategory = 1, CategoryIds = JsonSerializer.Serialize(new[] { root, child }),
                HasBrand = 0, BrandSlug = "", HasVendor = 0, VendorProductIds = "[]",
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
            scoped.Add("HasStoreBranchProducts", 1);
            scoped.Add("StoreBranchProductIds", JsonSerializer.Serialize(eligible));
            int sqlCount = await db.ExecuteScalarAsync<int>("SELECT COUNT(*) " + baseSql, scoped);
            Assert.Equal(sqlCount, eligible.Length);

            string pageSql = "SELECT p.Id " + baseSql +
                " ORDER BY p.Name ASC, p.Id ASC OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY";
            Guid[] all = (await db.QueryAsync<Guid>("SELECT p.Id " + baseSql + " ORDER BY p.Name ASC, p.Id ASC", scoped)).ToArray();
            for (int page = 0; page < 4; page++)
            {
                scoped.Add("Offset", page * 2);
                scoped.Add("PageSize", 2);
                Guid[] actual = (await db.QueryAsync<Guid>(pageSql, scoped)).ToArray();
                Assert.Equal(all.Skip(page * 2).Take(2), actual);
            }

            Guid[] byPrice = (await db.QueryAsync<Guid>(
                "SELECT p.Id " + baseSql + " ORDER BY p.BasePrice DESC, p.Name ASC, p.Id ASC", scoped)).ToArray();
            Assert.Equal([ids[3], ids[1], ids[0]], byPrice);

            scoped.Add("HasStoreBranchProducts", 1);
            scoped.Add("StoreBranchProductIds", "[]");
            Assert.Equal(0, await db.ExecuteScalarAsync<int>("SELECT COUNT(*) " + baseSql, scoped));
            scoped.Add("HasStoreBranchProducts", 0);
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
}
