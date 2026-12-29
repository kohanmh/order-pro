using OrderPro.Modules.Catalog.Bootstrapper;
using OrderPro.Modules.Catalog.Infrastructure.Products;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Catalog.Application.Products.Queries.SearchProductIds;
using OrderPro.Modules.Catalog.Infrastructure;
using Dapper;
using Microsoft.Data.SqlClient;
using OrderPro.Modules.Catalog.Application.Products.Queries.SearchProducts;

namespace OrderPro.Modules.Catalog.IntegrationTests;

public sealed class SearchProductsImageSqlTests
{
    [Fact]
    public void Search_sql_keeps_filters_and_loads_the_primary_image_once()
    {
        string sql = ProductLookupSql.SearchSql;

        Assert.Contains("img.[ImagePath]", sql, StringComparison.Ordinal);
        Assert.Contains(ProductLookupSql.PrimaryImageApplySql, sql, StringComparison.Ordinal);
        Assert.Contains("p.Name LIKE", sql, StringComparison.Ordinal);
        Assert.Contains("p.Sku LIKE", sql, StringComparison.Ordinal);
        Assert.Contains("p.Barcode LIKE", sql, StringComparison.Ordinal);
        Assert.Contains("@VendorId", sql, StringComparison.Ordinal);
        Assert.Contains("@BrandId", sql, StringComparison.Ordinal);
        Assert.Contains("@CategoryId", sql, StringComparison.Ordinal);
        Assert.Contains("p.[PiecesPerCarton]", sql, StringComparison.Ordinal);
        Assert.Contains("FETCH NEXT @Take ROWS ONLY", sql, StringComparison.Ordinal);
        Assert.DoesNotContain("SELECT *", sql, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Primary_image_apply_returns_one_path_or_null_without_per_product_queries()
    {
        string? configured = Environment.GetEnvironmentVariable("ORDERPRO_CATALOG_COUNT_TEST_SQLSERVER");
        if (string.IsNullOrWhiteSpace(configured))
        {
            Assert.Skip("ORDERPRO_CATALOG_COUNT_TEST_SQLSERVER is not set. This check needs a local SQL Server.");
        }

        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        var masterBuilder = new SqlConnectionStringBuilder(configured) { InitialCatalog = "master" };
        string databaseName = $"OrderPro_Search_Image_{Guid.NewGuid():N}";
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
                    Id uniqueidentifier NOT NULL PRIMARY KEY,
                    Name nvarchar(100) NOT NULL,
                    Slug nvarchar(100) NOT NULL DEFAULT '',
                    Sku nvarchar(100) NOT NULL DEFAULT '',
                    Barcode nvarchar(100) NULL,
                    SearchName nvarchar(100) NOT NULL DEFAULT '',
                    IsActive bit NOT NULL DEFAULT 1);
                CREATE TABLE [catalog].ProductImages (
                    Id uniqueidentifier NOT NULL PRIMARY KEY,
                    ProductId uniqueidentifier NOT NULL,
                    ImagePath nvarchar(200) NOT NULL,
                    IsPrimary bit NOT NULL,
                    SortOrder int NOT NULL,
                    IsArchived bit NOT NULL);
                """);

            var withPrimary = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa1");
            var withoutImage = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa2");
            var archivedOnly = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa3");
            await db.ExecuteAsync(
                """
                INSERT INTO [catalog].Products (Id, Name) VALUES
                    (@WithPrimary, N'With primary'),
                    (@WithoutImage, N'No image'),
                    (@ArchivedOnly, N'Archived only');
                INSERT INTO [catalog].ProductImages
                    (Id, ProductId, ImagePath, IsPrimary, SortOrder, IsArchived)
                VALUES
                    (@SecondaryId, @WithPrimary, N'secondary.png', 0, 0, 0),
                    (@PrimaryId, @WithPrimary, N'primary.png', 1, 9, 0),
                    (@ArchivedId, @ArchivedOnly, N'archived.png', 1, 0, 1);
                """,
                new
                {
                    WithPrimary = withPrimary,
                    WithoutImage = withoutImage,
                    ArchivedOnly = archivedOnly,
                    SecondaryId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbb1"),
                    PrimaryId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbb2"),
                    ArchivedId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbb3")
                });

            string sql =
                $"""
                SELECT p.Id, img.ImagePath
                FROM [catalog].Products AS p
                {ProductLookupSql.PrimaryImageApplySql}
                ORDER BY p.Name
                """;
            List<ImageRow> rows = (await db.QueryAsync<ImageRow>(
                new CommandDefinition(sql, cancellationToken: cancellationToken))).AsList();

            Assert.Equal(3, rows.Count);
            Assert.Equal("primary.png", rows.Single(row => row.Id == withPrimary).ImagePath);
            Assert.Null(rows.Single(row => row.Id == withoutImage).ImagePath);
            Assert.Null(rows.Single(row => row.Id == archivedOnly).ImagePath);

            await db.ExecuteAsync(new CommandDefinition(
                "UPDATE [catalog].Products SET IsActive = 0 WHERE Id = @Id;",
                new { Id = archivedOnly }, cancellationToken: cancellationToken));
            using var configuration = new ConfigurationManager
            {
                ["ConnectionStrings:WriteDatabase"] = testBuilder.ConnectionString,
                ["ConnectionStrings:ReadDatabase"] = CatalogQueryTestServices.ReadPlaceholder(testBuilder.ConnectionString),
                ["Catalog:Ordering:BaseUrl"] = "http://127.0.0.1:1/"
            };
            await using ServiceProvider provider = new ServiceCollection()
                .AddLogging()
                .AddCatalogModule(configuration)
                .AddKeyedScoped<IDbConnectionFactory>(typeof(CatalogQueryModule), (_, _) => new DbConnectionFactory(testBuilder.ConnectionString))
                .BuildServiceProvider();
            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            IProductIdSearchRepository repository = scope.ServiceProvider.GetRequiredService<IProductIdSearchRepository>();
            Assert.Empty(await repository.SearchAsync("Archived", "Archived", "", "", false, cancellationToken));
            Assert.Equal(archivedOnly, Assert.Single(await repository.SearchAsync("Archived", "Archived", "", "", true, cancellationToken)));
        }
        finally
        {
            await master.ExecuteAsync(
                $"""
                ALTER DATABASE [{databaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
                DROP DATABASE [{databaseName}];
                """);
        }
    }

    private sealed record ImageRow(Guid Id, string? ImagePath);
}
