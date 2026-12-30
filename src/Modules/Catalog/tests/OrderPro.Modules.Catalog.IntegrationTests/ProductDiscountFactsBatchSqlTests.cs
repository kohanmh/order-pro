using Microsoft.Extensions.DependencyInjection;
using OrderPro.Modules.Catalog.Application.Products.Queries;
using System.Data;
using System.Diagnostics.CodeAnalysis;
using OrderPro.Modules.Catalog.Domain.Products;
using System.Data.Common;
using Dapper;
using Microsoft.Data.SqlClient;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Identity;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetProductDiscountFacts;

namespace OrderPro.Modules.Catalog.IntegrationTests;

public sealed class ProductDiscountFactsBatchSqlTests
{
    [Fact]
    public async Task Shared_catalog_reads_stay_flat_for_one_twelve_and_one_hundred_products()
    {
        string? configured = Environment.GetEnvironmentVariable("ORDERPRO_CATALOG_COUNT_TEST_SQLSERVER");
        if (string.IsNullOrWhiteSpace(configured))
        {
            Assert.Skip("ORDERPRO_CATALOG_COUNT_TEST_SQLSERVER is not set. This check needs a local SQL Server.");
        }

        var masterBuilder = new SqlConnectionStringBuilder(configured) { InitialCatalog = "master" };
        string databaseName = $"OrderPro_Facts_{Guid.NewGuid():N}";
        var testBuilder = new SqlConnectionStringBuilder(masterBuilder.ConnectionString)
        {
            InitialCatalog = databaseName
        };
        await using var master = new SqlConnection(masterBuilder.ConnectionString);
        await master.OpenAsync(TestContext.Current.CancellationToken);
        await master.ExecuteAsync($"CREATE DATABASE [{databaseName}]");
        try
        {
            await using var setup = new SqlConnection(testBuilder.ConnectionString);
            await setup.OpenAsync(TestContext.Current.CancellationToken);
            await SeedAsync(setup);
            var access = new OpenAccess();
            int[] counts = new int[3];
            int index = 0;
            foreach (int size in new[] { 1, 12, 100 })
            {
                var factory = new CountingFactory(testBuilder.ConnectionString);
                Guid[] ids = Enumerable.Range(1, size).Select(ProductId).ToArray();
                Result<IReadOnlyList<ProductDiscountFactsResponse>> result =
                    await ReadManyAsync(
                        testBuilder.ConnectionString,
                        factory,
                        access,
                        ids,
                        Guid.Empty,
                        TestContext.Current.CancellationToken);
                Assert.True(result.IsSuccess);
                Assert.Equal(size, result.Value.Count);
                Assert.Equal(factory.Connections * 2, factory.Commands);
                counts[index++] = factory.Connections;
            }

            Assert.Equal(counts[0], counts[1]);
            Assert.Equal(counts[1], counts[2]);
            Assert.InRange(counts[0], 4, 6);

            var singleFactory = new CountingFactory(testBuilder.ConnectionString);
            Result<IReadOnlyList<ProductDiscountFactsResponse>> single = await ReadManyAsync(
                testBuilder.ConnectionString,
                singleFactory,
                access,
                [ProductId(2)],
                Guid.Empty,
                TestContext.Current.CancellationToken);
            var batchFactory = new CountingFactory(testBuilder.ConnectionString);
            Result<IReadOnlyList<ProductDiscountFactsResponse>> batch = await ReadManyAsync(
                testBuilder.ConnectionString,
                batchFactory,
                access,
                Enumerable.Range(1, 12).Select(ProductId).ToArray(),
                Guid.Empty,
                TestContext.Current.CancellationToken);
            ProductDiscountFactsResponse fromSingle = single.Value[0];
            ProductDiscountFactsResponse fromBatch = batch.Value.Single(item => item.ProductId == ProductId(2));
            Assert.Equal(fromSingle.TaxPercent, fromBatch.TaxPercent);
            Assert.Equal(fromSingle.CategoryIds, fromBatch.CategoryIds);
            Assert.Equal(fromSingle.AllowedPaymentMethodIds, fromBatch.AllowedPaymentMethodIds);
            Assert.Equal(fromSingle.AllowedDeliveryMethodIds, fromBatch.AllowedDeliveryMethodIds);
            Assert.Equal(10m, batch.Value.Single(item => item.ProductId == ProductId(1)).TaxPercent);
            Assert.Equal(8m, fromBatch.TaxPercent);
            Assert.Equal(
                [Guid.Parse("30000000-0000-0000-0000-000000000001")],
                fromBatch.AllowedPaymentMethodIds);
            Assert.Null(fromBatch.AllowedDeliveryMethodIds);

            Guid inactiveId = ProductId(201);
            await setup.ExecuteAsync(
                """
                INSERT INTO [catalog].Products
                    (Id, Name, Sku, Unit, MinOrderQuantity, MaxOrderQuantity, PackSize, PiecesPerCarton, TaxRateId, IsActive)
                VALUES (@Id, N'Inactive', N'SKU-201', N'piece', 1, 1000, 1, 1, NULL, 0);
                """,
                new { Id = inactiveId });
            Result<IReadOnlyList<ProductDiscountFactsResponse>> inactive = await ReadManyAsync(
                testBuilder.ConnectionString,
                new CountingFactory(testBuilder.ConnectionString),
                access,
                [inactiveId],
                Guid.Empty,
                TestContext.Current.CancellationToken);
            Assert.True(inactive.IsFailure);
            Assert.Equal(ProductErrors.NotFound(inactiveId).Code, inactive.Error.Code);

            Guid missingId = ProductId(202);
            Result<IReadOnlyList<ProductDiscountFactsResponse>> missing = await ReadManyAsync(
                testBuilder.ConnectionString,
                new CountingFactory(testBuilder.ConnectionString),
                access,
                [missingId],
                Guid.Empty,
                TestContext.Current.CancellationToken);
            Assert.True(missing.IsFailure);
            Assert.Equal(ProductErrors.NotFound(missingId).Code, missing.Error.Code);

            Result<IReadOnlyList<ProductDiscountFactsResponse>> denied = await ReadManyAsync(
                testBuilder.ConnectionString,
                new CountingFactory(testBuilder.ConnectionString),
                new ClosedAccess(),
                [ProductId(2)],
                Guid.Parse("40000000-0000-0000-0000-000000000001"),
                TestContext.Current.CancellationToken);
            Assert.True(denied.IsFailure);
            Assert.Equal(ProductErrors.CategoryNotPermitted.Code, denied.Error.Code);

            var left = Guid.Parse("10000000-0000-0000-0000-000000000004");
            var right = Guid.Parse("10000000-0000-0000-0000-000000000005");
            var leftPay = Guid.Parse("30000000-0000-0000-0000-000000000002");
            var rightPay = Guid.Parse("30000000-0000-0000-0000-000000000003");
            Guid emptyIntersection = ProductId(203);
            Guid unrestricted = ProductId(204);
            await setup.ExecuteAsync(
                """
                INSERT INTO [catalog].Categories (Id, Name, ParentId, TaxRateId, IsActive)
                VALUES (@Left, N'Left', NULL, NULL, 1), (@Right, N'Right', NULL, NULL, 1);
                INSERT INTO [catalog].CategoryMethodRestrictions (CategoryId, Kind, MethodId)
                VALUES (@Left, N'Payment', @LeftPay), (@Right, N'Payment', @RightPay);
                INSERT INTO [catalog].Products
                    (Id, Name, Sku, Unit, MinOrderQuantity, MaxOrderQuantity, PackSize, PiecesPerCarton, TaxRateId, IsActive)
                VALUES
                    (@EmptyId, N'Empty', N'SKU-203', N'piece', 1, 1000, 1, 1, NULL, 1),
                    (@OpenId, N'Open', N'SKU-204', N'piece', 1, 1000, 1, 1, NULL, 1);
                INSERT INTO [catalog].ProductCategories (ProductId, CategoryId)
                VALUES (@EmptyId, @Left), (@EmptyId, @Right), (@OpenId, @Other);
                """,
                new
                {
                    left,
                    right,
                    leftPay,
                    rightPay,
                    EmptyId = emptyIntersection,
                    OpenId = unrestricted,
                    other = Guid.Parse("10000000-0000-0000-0000-000000000003")
                });
            Result<IReadOnlyList<ProductDiscountFactsResponse>> limits = await ReadManyAsync(
                testBuilder.ConnectionString,
                new CountingFactory(testBuilder.ConnectionString),
                access,
                [emptyIntersection, unrestricted],
                Guid.Empty,
                TestContext.Current.CancellationToken);
            Assert.True(limits.IsSuccess);
            Assert.Empty(limits.Value.Single(item => item.ProductId == emptyIntersection).AllowedPaymentMethodIds!);
            Assert.Null(limits.Value.Single(item => item.ProductId == unrestricted).AllowedPaymentMethodIds);
            Assert.Null(limits.Value.Single(item => item.ProductId == unrestricted).AllowedDeliveryMethodIds);
        }
        finally
        {
            await master.ExecuteAsync($"ALTER DATABASE [{databaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{databaseName}]");
        }
    }

    private static Guid ProductId(int number) =>
        Guid.Parse($"00000000-0000-0000-0000-{number:D12}");

    private static async Task SeedAsync(SqlConnection connection)
    {
        await connection.ExecuteAsync("CREATE SCHEMA [catalog]");
        await connection.ExecuteAsync(
            """
            CREATE TABLE [catalog].Products (
                VendorID uniqueidentifier NULL,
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
            CREATE TABLE [catalog].TaxRates (
                Id uniqueidentifier NOT NULL PRIMARY KEY,
                Name nvarchar(100) NOT NULL,
                [Percent] decimal(9, 4) NOT NULL,
                IsDefault bit NOT NULL,
                IsActive bit NOT NULL,
                CreatedAtUtc datetime2 NOT NULL);
            CREATE TABLE [catalog].CategoryMethodRestrictions (
                CategoryId uniqueidentifier NOT NULL,
                Kind nvarchar(20) NOT NULL,
                MethodId uniqueidentifier NOT NULL);
            """);
        var parent = Guid.Parse("10000000-0000-0000-0000-000000000001");
        var child = Guid.Parse("10000000-0000-0000-0000-000000000002");
        var other = Guid.Parse("10000000-0000-0000-0000-000000000003");
        var productTax = Guid.Parse("20000000-0000-0000-0000-000000000001");
        var parentTax = Guid.Parse("20000000-0000-0000-0000-000000000002");
        var defaultTax = Guid.Parse("20000000-0000-0000-0000-000000000003");
        var payment = Guid.Parse("30000000-0000-0000-0000-000000000001");
        await connection.ExecuteAsync(
            """
            INSERT INTO [catalog].TaxRates (Id, Name, [Percent], IsDefault, IsActive, CreatedAtUtc)
            VALUES (@ProductTax, N'Product', 10, 0, 1, '2026-01-01'),
                   (@ParentTax, N'Parent', 8, 0, 1, '2026-01-02'),
                   (@DefaultTax, N'Default', 5, 1, 1, '2026-01-03');
            INSERT INTO [catalog].Categories (Id, Name, ParentId, TaxRateId, IsActive)
            VALUES (@Parent, N'Parent', NULL, @ParentTax, 1),
                   (@Child, N'Child', @Parent, NULL, 1),
                   (@Other, N'Other', NULL, NULL, 1);
            INSERT INTO [catalog].CategoryMethodRestrictions (CategoryId, Kind, MethodId)
            VALUES (@Child, N'Payment', @Payment);
            """,
            new { parent, child, other, productTax, parentTax, defaultTax, payment });
        for (int number = 1; number <= 100; number++)
        {
            Guid productId = ProductId(number);
            Guid? taxRateId = number == 1 ? productTax : null;
            await connection.ExecuteAsync(
                """
                INSERT INTO [catalog].Products
                    (Id, Name, Sku, Unit, MinOrderQuantity, MaxOrderQuantity, PackSize, PiecesPerCarton, TaxRateId, IsActive)
                VALUES
                    (@Id, @Name, @Sku, N'piece', 1, 1000, 1, 1, @TaxRateId, 1);
                INSERT INTO [catalog].ProductCategories (ProductId, CategoryId)
                VALUES (@Id, @Child), (@Id, @Other);
                """,
                new
                {
                    Id = productId,
                    Name = $"Product {number}",
                    Sku = $"SKU-{number}",
                    TaxRateId = taxRateId,
                    child,
                    other
                });
        }
    }

    private sealed class OpenAccess : IUserProductAccess
    {
        public Task<Result<ProductCategoryGrant>> GetAsync(Guid userId, CancellationToken cancellationToken) =>
            Task.FromResult(Result.Success(new ProductCategoryGrant(false, [])));
    }

    private static async Task<Result<IReadOnlyList<ProductDiscountFactsResponse>>> ReadManyAsync(
        string connectionString, IDbConnectionFactory factory, IUserProductAccess access,
        IReadOnlyList<Guid> ids, Guid userId, CancellationToken cancellationToken)
    {
        await using ServiceProvider provider = CatalogQueryTestServices.Create(factory, connectionString);
        await using AsyncServiceScope scope = provider.CreateAsyncScope();
        return await ProductDiscountFactsReader.ReadManyAsync(
            scope.ServiceProvider.GetRequiredService<IProductDiscountQueryRepository>(),
            scope.ServiceProvider.GetRequiredService<IProductCardQueryRepository>(),
            access, ids, userId, cancellationToken);
    }

    private sealed class CountingFactory(string connectionString) : IDbConnectionFactory
    {
        public int Commands { get; private set; }
        public int Connections { get; private set; }

        [SuppressMessage(
            "Reliability",
            "CA2000:Dispose objects before losing scope",
            Justification = "CountingConnection takes ownership and disposes the inner SqlConnection.")]
        public async ValueTask<DbConnection> OpenConnectionAsync(CancellationToken cancellationToken = default)
        {
            var connection = new SqlConnection(connectionString);
            try
            {
                await connection.OpenAsync(cancellationToken);
                Connections++;
                return new CountingConnection(connection, () => Commands++);
            }
            catch
            {
                await connection.DisposeAsync();
                throw;
            }
        }
    }

    private sealed class ClosedAccess : IUserProductAccess
    {
        public Task<Result<ProductCategoryGrant>> GetAsync(Guid userId, CancellationToken cancellationToken) =>
            Task.FromResult(Result.Success(new ProductCategoryGrant(true, [Guid.Parse("90000000-0000-0000-0000-000000000001")])));
    }

    private sealed class CountingConnection(SqlConnection inner, Action count) : DbConnection
    {
        [AllowNull]
        public override string ConnectionString
        {
            get => inner.ConnectionString;
            set => inner.ConnectionString = value ?? string.Empty;
        }
        public override string Database => inner.Database;
        public override string DataSource => inner.DataSource;
        public override string ServerVersion => inner.ServerVersion;
        public override ConnectionState State => inner.State;
        public override void ChangeDatabase(string databaseName) => inner.ChangeDatabase(databaseName);
        public override void Close() => inner.Close();
        public override void Open() => inner.Open();
        protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel) =>
            inner.BeginTransaction(isolationLevel);
        protected override DbCommand CreateDbCommand()
        {
            count();
            return inner.CreateCommand();
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                inner.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
