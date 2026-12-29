using Microsoft.Extensions.DependencyInjection;
using OrderPro.Modules.Catalog.Application.Products.Queries;
using System.Data.Common;
using Dapper;
using Microsoft.Data.SqlClient;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Identity;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetProductDiscountFacts;

namespace OrderPro.Modules.Catalog.IntegrationTests;

/// <summary>
/// Regression coverage for the lightweight bulk scope check behind discount
/// suggestions: one bulk read must drop only the ineligible products (parent/
/// child expansion, multi-category products, unrestricted vs restricted-empty,
/// inactive/missing) so a single denied candidate can never fail the batch.
/// </summary>
public sealed class PermittedProductIdsSqlTests
{
    private static readonly Guid Parent = Guid.Parse("10000000-0000-0000-0000-000000000001");
    private static readonly Guid Child = Guid.Parse("10000000-0000-0000-0000-000000000002");
    private static readonly Guid Other = Guid.Parse("10000000-0000-0000-0000-000000000003");
    private static readonly Guid UserId = Guid.Parse("40000000-0000-0000-0000-000000000001");

    private static Guid ProductId(int number) =>
        Guid.Parse($"00000000-0000-0000-0000-{number:D12}");

    [Fact]
    public async Task Permitted_ids_follow_category_scope_and_preserve_input_order()
    {
        string? configured = Environment.GetEnvironmentVariable("ORDERPRO_CATALOG_COUNT_TEST_SQLSERVER");
        if (string.IsNullOrWhiteSpace(configured))
        {
            Assert.Skip("ORDERPRO_CATALOG_COUNT_TEST_SQLSERVER is not set. This check needs a local SQL Server.");
        }

        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        var masterBuilder = new SqlConnectionStringBuilder(configured) { InitialCatalog = "master" };
        string databaseName = $"OrderPro_Permitted_{Guid.NewGuid():N}";
        var testBuilder = new SqlConnectionStringBuilder(masterBuilder.ConnectionString)
        {
            InitialCatalog = databaseName
        };
        await using var master = new SqlConnection(masterBuilder.ConnectionString);
        await master.OpenAsync(cancellationToken);
        await master.ExecuteAsync($"CREATE DATABASE [{databaseName}]");
        try
        {
            await using (var setup = new SqlConnection(testBuilder.ConnectionString))
            {
                await setup.OpenAsync(cancellationToken);
                await SeedAsync(setup);
            }

            var factory = new SqlFactory(testBuilder.ConnectionString);
            Guid childProduct = ProductId(1);
            Guid otherProduct = ProductId(2);
            Guid multiProduct = ProductId(3);
            Guid uncategorized = ProductId(4);
            Guid inactiveProduct = ProductId(5);
            Guid missingProduct = ProductId(6);
            Guid inactiveCategoryProduct = ProductId(7);

            // Unrestricted user: active products with an active category, in input order.
            Result<IReadOnlyList<Guid>> unrestricted = await ReadPermittedIdsAsync(
                testBuilder.ConnectionString,
                factory,
                new GrantAccess(new ProductCategoryGrant(false, [])),
                [otherProduct, childProduct, missingProduct, inactiveProduct, multiProduct, uncategorized, inactiveCategoryProduct],
                Guid.Empty,
                cancellationToken);
            Assert.True(unrestricted.IsSuccess);
            Assert.Equal(
                [otherProduct, childProduct, multiProduct],
                unrestricted.Value);

            // Restricted to the parent: the child expands, a multi-category
            // product passes through its allowed category, an uncategorized
            // product and the inactive product are dropped.
            Result<IReadOnlyList<Guid>> restricted = await ReadPermittedIdsAsync(
                testBuilder.ConnectionString,
                factory,
                new GrantAccess(new ProductCategoryGrant(true, [Parent])),
                [childProduct, otherProduct, multiProduct, uncategorized, inactiveProduct],
                UserId,
                cancellationToken);
            Assert.True(restricted.IsSuccess);
            Assert.Equal([childProduct, multiProduct], restricted.Value);

            // Restricted with no permitted categories is not "unrestricted".
            Result<IReadOnlyList<Guid>> noneAllowed = await ReadPermittedIdsAsync(
                testBuilder.ConnectionString,
                factory,
                new GrantAccess(new ProductCategoryGrant(true, [])),
                [childProduct, multiProduct],
                UserId,
                cancellationToken);
            Assert.True(noneAllowed.IsSuccess);
            Assert.Empty(noneAllowed.Value);

            // Identity failure must fail closed, never treat products as allowed.
            Result<IReadOnlyList<Guid>> failingAccess = await ReadPermittedIdsAsync(
                testBuilder.ConnectionString,
                factory,
                new FailingAccess(),
                [childProduct, multiProduct],
                UserId,
                cancellationToken);
            Assert.True(failingAccess.IsSuccess);
            Assert.Empty(failingAccess.Value);
        }
        finally
        {
            await master.ExecuteAsync(
                $"ALTER DATABASE [{databaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{databaseName}]");
        }
    }

    private static async Task SeedAsync(SqlConnection connection)
    {
        await connection.ExecuteAsync("CREATE SCHEMA [catalog]");
        await connection.ExecuteAsync(
            """
            CREATE TABLE [catalog].Products (
                Id uniqueidentifier NOT NULL PRIMARY KEY,
                Name nvarchar(100) NOT NULL,
                Sku nvarchar(40) NOT NULL,
                Unit nvarchar(20) NOT NULL,
                MinOrderQuantity int NOT NULL,
                MaxOrderQuantity int NOT NULL,
                PackSize int NOT NULL,
                PiecesPerCarton int NOT NULL,
                TaxRateId uniqueidentifier NULL,
                IsActive bit NOT NULL);
            CREATE TABLE [catalog].ProductCategories (
                ProductId uniqueidentifier NOT NULL,
                CategoryId uniqueidentifier NOT NULL);
            CREATE TABLE [catalog].Categories (
                Id uniqueidentifier NOT NULL PRIMARY KEY,
                Name nvarchar(100) NOT NULL,
                ParentId uniqueidentifier NULL,
                TaxRateId uniqueidentifier NULL,
                Slug nvarchar(200) NULL,
                IsActive bit NOT NULL);
            """);
        await connection.ExecuteAsync(
            """
            INSERT INTO [catalog].Categories (Id, Name, ParentId, TaxRateId, Slug, IsActive)
            VALUES (@Parent, N'Parent', NULL, NULL, N'parent', 1),
                   (@Child, N'Child', @Parent, NULL, N'child', 1),
                   (@Other, N'Other', NULL, NULL, N'other', 1),
                   (@InactiveCategory, N'Inactive', @Parent, NULL, N'inactive', 0);
            INSERT INTO [catalog].Products
                (Id, Name, Sku, Unit, MinOrderQuantity, MaxOrderQuantity, PackSize, PiecesPerCarton, TaxRateId, IsActive)
            VALUES
                (@P1, N'ChildProduct', N'SKU-1', N'piece', 1, 1000, 1, 1, NULL, 1),
                (@P2, N'OtherProduct', N'SKU-2', N'piece', 1, 1000, 1, 1, NULL, 1),
                (@P3, N'MultiProduct', N'SKU-3', N'piece', 1, 1000, 1, 1, NULL, 1),
                (@P4, N'Uncategorized', N'SKU-4', N'piece', 1, 1000, 1, 1, NULL, 1),
                (@P5, N'InactiveChild', N'SKU-5', N'piece', 1, 1000, 1, 1, NULL, 0),
                (@P7, N'InactiveCategory', N'SKU-7', N'piece', 1, 1000, 1, 1, NULL, 1);
            INSERT INTO [catalog].ProductCategories (ProductId, CategoryId)
            VALUES (@P1, @Child), (@P2, @Other), (@P3, @Child), (@P3, @Other), (@P5, @Child),
                   (@P7, @InactiveCategory);
            """,
            new
            {
                Parent,
                Child,
                Other,
                P1 = ProductId(1),
                P2 = ProductId(2),
                P3 = ProductId(3),
                P4 = ProductId(4),
                P5 = ProductId(5),
                P7 = ProductId(7),
                InactiveCategory = Guid.NewGuid()
            });
    }

    private sealed class GrantAccess(ProductCategoryGrant grant) : IUserProductAccess
    {
        public Task<Result<ProductCategoryGrant>> GetAsync(Guid userId, CancellationToken cancellationToken) =>
            Task.FromResult(Result.Success(grant));
    }

    private sealed class FailingAccess : IUserProductAccess
    {
        public Task<Result<ProductCategoryGrant>> GetAsync(Guid userId, CancellationToken cancellationToken) =>
            Task.FromResult(Result.Failure<ProductCategoryGrant>(
                Error.Problem("Identity.Unavailable", "Identity unavailable.")));
    }

    private static async Task<Result<IReadOnlyList<Guid>>> ReadPermittedIdsAsync(
        string connectionString, IDbConnectionFactory factory, IUserProductAccess access,
        IReadOnlyList<Guid> ids, Guid userId, CancellationToken cancellationToken)
    {
        await using ServiceProvider provider = CatalogQueryTestServices.Create(factory, connectionString);
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        return await ProductDiscountFactsReader.ReadPermittedIdsAsync(
            scope.ServiceProvider.GetRequiredService<IProductDiscountQueryRepository>(),
            scope.ServiceProvider.GetRequiredService<IProductCardQueryRepository>(),
            access, ids, userId, cancellationToken);
    }

    private sealed class SqlFactory(string connectionString) : IDbConnectionFactory
    {
        public async ValueTask<DbConnection> OpenConnectionAsync(CancellationToken cancellationToken = default)
        {
            var connection = new SqlConnection(connectionString);
            await connection.OpenAsync(cancellationToken);
            return connection;
        }
    }
}
