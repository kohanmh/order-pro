using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Catalog.Application.Products.Queries;
using OrderPro.Modules.Catalog.Infrastructure;
using System.Data.Common;
using Dapper;
using Microsoft.Data.SqlClient;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Products.Queries.ExportAdminProducts;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetAdminProducts;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetAdminProductSelection;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Catalog.IntegrationTests;

/// <summary>
/// Admin product list filters against a real SQL catalog: each filter alone,
/// combined filters, paging totals, and one row per product.
/// </summary>
public sealed class AdminProductListFilterSqlTests
{
    private static readonly Guid VendorA = Guid.Parse("40000000-0000-0000-0000-0000000000a1");
    private static readonly Guid VendorB = Guid.Parse("40000000-0000-0000-0000-0000000000a2");
    private static readonly Guid BrandA = Guid.Parse("40000000-0000-0000-0000-0000000000b1");
    private static readonly Guid Level1 = Guid.Parse("40000000-0000-0000-0000-0000000000c1");
    private static readonly Guid Level2 = Guid.Parse("40000000-0000-0000-0000-0000000000c2");
    private static readonly Guid Level3 = Guid.Parse("40000000-0000-0000-0000-0000000000c3");
    private static readonly Guid OtherRoot = Guid.Parse("40000000-0000-0000-0000-0000000000c4");

    private static Guid P(int number) => Guid.Parse($"50000000-0000-0000-0000-{number:D12}");

    [Fact]
    public async Task Sku_and_barcode_filter_only_their_own_column()
    {
        await using Harness harness = await Harness.CreateAsync();

        Assert.Equal([P(1)], Ids(await harness.ListAsync(new(1, 25, Sku: " AB_1 "))));
        Assert.Equal([P(2)], Ids(await harness.ListAsync(new(1, 25, Barcode: "0626"))));
        Assert.Empty((await harness.ListAsync(new(1, 25, Sku: "0626"))).Items);
        Assert.Empty((await harness.ListAsync(new(1, 25, Barcode: "AB_1"))).Items);
    }

    [Fact]
    public async Task Vendor_filter_matches_owned_and_offered_products_once()
    {
        await using Harness harness = await Harness.CreateAsync();

        PaginatedResult<ProductAdminResponse> owner = await harness.ListAsync(new(1, 25, VendorId: VendorA));
        PaginatedResult<ProductAdminResponse> offering = await harness.ListAsync(new(1, 25, VendorId: VendorB));

        Assert.Equal([P(1), P(2)], Ids(owner));
        Assert.Equal([P(1), P(3)], Ids(offering));
        Assert.Equal(2, offering.TotalCount);
        ProductAdminResponse shared = Assert.Single(offering.Items, item => item.Id == P(1));
        Assert.Equal([VendorA, VendorB], shared.Vendors.Select(vendor => vendor.Id));
    }

    [Fact]
    public async Task Parent_category_includes_every_descendant_without_duplicates()
    {
        await using Harness harness = await Harness.CreateAsync();

        // Product 1 sits in levels 1, 2 and 3 at once.
        Assert.Equal([P(1), P(2), P(3)], Ids(await harness.ListAsync(new(1, 25, CategoryId: Level1))));
        Assert.Equal([P(1), P(2), P(3)], Ids(await harness.ListAsync(new(1, 25, CategoryIds: $"{Level1}"))));
        Assert.Equal([P(1), P(3)], Ids(await harness.ListAsync(new(1, 25, CategoryId: Level2))));
        Assert.Equal([P(1), P(3)], Ids(await harness.ListAsync(new(1, 25, CategoryId: Level3))));
        Assert.Equal(3, (await harness.ListAsync(new(1, 25, CategoryId: Level1))).TotalCount);
    }

    [Fact]
    public async Task Filters_combine_before_paging_and_the_total_covers_every_page()
    {
        await using Harness harness = await Harness.CreateAsync();

        PaginatedResult<ProductAdminResponse> combined = await harness.ListAsync(
            new(1, 25, IsActive: true, BrandId: BrandA, CategoryId: Level1, VendorId: VendorB, Barcode: "62"));
        PaginatedResult<ProductAdminResponse> first = await harness.ListAsync(new(1, 2, CategoryId: Level1));
        PaginatedResult<ProductAdminResponse> second = await harness.ListAsync(new(2, 2, CategoryId: Level1));

        Assert.Equal([P(1)], Ids(combined));
        Assert.Equal([P(1), P(2)], Ids(first));
        Assert.Equal([P(3)], Ids(second));
        Assert.Equal((3, 3), (first.TotalCount, second.TotalCount));
    }

    [Fact]
    public async Task Unit_filter_still_works_and_no_filter_returns_everything()
    {
        await using Harness harness = await Harness.CreateAsync();

        Assert.Equal([P(4)], Ids(await harness.ListAsync(new(1, 25, Unit: "Carton"))));
        Assert.Equal(4, (await harness.ListAsync(new(1, 25))).TotalCount);
    }

    [Fact]
    public async Task Export_and_selection_cover_the_same_rows_as_the_list()
    {
        await using Harness harness = await Harness.CreateAsync();
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;

        Result<IReadOnlyList<ProductSelectionResponse>> selection =
            await new GetAdminProductSelectionQueryHandler(harness.Repository, new FakePricing())
                .Handle(new(CategoryId: Level1, VendorId: VendorB), cancellationToken);
        Result<IReadOnlyList<ProductExportResponse>> export =
            await new ExportAdminProductsQueryHandler(harness.Repository, new FakePricing())
                .Handle(new(CategoryId: Level1, VendorId: VendorB), cancellationToken);

        Assert.Equal([P(1), P(3)], selection.Value.Select(row => row.Id));
        Assert.Equal(["AB_1", "CC-3"], export.Value.Select(row => row.Sku));
    }

    private static Guid[] Ids(PaginatedResult<ProductAdminResponse> page) => [.. page.Items.Select(item => item.Id)];

    private sealed class Harness : IAsyncDisposable
    {
        private readonly string _databaseName;
        private readonly SqlConnection _master;
        private readonly ServiceProvider _provider;
        private readonly IServiceScope _scope;

        private Harness(string connectionString, string databaseName, SqlConnection master)
        {
            IServiceCollection services = new ServiceCollection().AddLogging();
            services.AddModuleReadPersistence<CatalogQueryModule>(new ConfigurationBuilder().Build(), "catalog", "catalog",
                typeof(CatalogInfrastructure).Assembly, true, [], enforceSchemaOwnership: true, readConnections: new SqlFactory(connectionString));
            _provider = services.BuildServiceProvider();
            _scope = _provider.CreateScope();
            Repository = _scope.ServiceProvider.GetRequiredService<IAdminProductQueryRepository>();
            _databaseName = databaseName;
            _master = master;
        }

        public IAdminProductQueryRepository Repository { get; }

        public static async Task<Harness> CreateAsync()
        {
            string? configured = Environment.GetEnvironmentVariable("ORDERPRO_CATALOG_COUNT_TEST_SQLSERVER");
            if (string.IsNullOrWhiteSpace(configured))
            {
                Assert.Skip("ORDERPRO_CATALOG_COUNT_TEST_SQLSERVER is not set. This check needs a local SQL Server.");
            }

            CancellationToken cancellationToken = TestContext.Current.CancellationToken;
            string databaseName = $"OrderPro_AdminProducts_{Guid.NewGuid():N}";
            var masterBuilder = new SqlConnectionStringBuilder(configured) { InitialCatalog = "master" };
            var testBuilder = new SqlConnectionStringBuilder(configured) { InitialCatalog = databaseName };
            var master = new SqlConnection(masterBuilder.ConnectionString);
            await master.OpenAsync(cancellationToken);
            await master.ExecuteAsync($"CREATE DATABASE [{databaseName}]");
            await using (var setup = new SqlConnection(testBuilder.ConnectionString))
            {
                await setup.OpenAsync(cancellationToken);
                await SeedAsync(setup);
            }

            return new Harness(testBuilder.ConnectionString, databaseName, master);
        }

        public async Task<PaginatedResult<ProductAdminResponse>> ListAsync(GetAdminProductsQuery query)
        {
            Result<PaginatedResult<ProductAdminResponse>> result =
                await new GetAdminProductsQueryHandler(Repository, new FakeStorage(), new FakePricing())
                    .Handle(query, TestContext.Current.CancellationToken);
            Assert.True(result.IsSuccess);
            return result.Value;
        }

        public async ValueTask DisposeAsync()
        {
            _scope.Dispose();
            await _provider.DisposeAsync();
            SqlConnection.ClearAllPools();
            await _master.ExecuteAsync(
                $"ALTER DATABASE [{_databaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{_databaseName}]");
            await _master.DisposeAsync();
        }

        private static async Task SeedAsync(SqlConnection connection)
        {
            await connection.ExecuteAsync("CREATE SCHEMA [catalog]");
            await connection.ExecuteAsync(
                """
                CREATE TABLE [catalog].Products (
                    Id uniqueidentifier NOT NULL PRIMARY KEY, Name nvarchar(100) NOT NULL,
                    Slug nvarchar(100) NOT NULL DEFAULT N'', Sku nvarchar(40) NOT NULL, Barcode nvarchar(40) NOT NULL,
                    SearchName nvarchar(100) NOT NULL DEFAULT N'', BrandId uniqueidentifier NULL,
                    VendorID uniqueidentifier NULL, TaxRateId uniqueidentifier NULL,
                    Description nvarchar(200) NOT NULL DEFAULT N'', Unit nvarchar(20) NOT NULL,
                    MinOrderQuantity int NOT NULL DEFAULT 1, MaxOrderQuantity int NOT NULL DEFAULT 10,
                    PackSize int NOT NULL DEFAULT 1, PiecesPerCarton int NOT NULL DEFAULT 1,
                    BasePrice decimal(18,2) NOT NULL DEFAULT 100, IsActive bit NOT NULL,
                    IsFeatured bit NOT NULL DEFAULT 0, SortOrder int NOT NULL DEFAULT 0, RowVersion rowversion NOT NULL);
                CREATE TABLE [catalog].Brands (Id uniqueidentifier NOT NULL PRIMARY KEY, Name nvarchar(100) NOT NULL);
                CREATE TABLE [catalog].TaxRates (
                    Id uniqueidentifier NOT NULL PRIMARY KEY, Name nvarchar(100) NOT NULL, [Percent] decimal(9,4) NOT NULL);
                CREATE TABLE [catalog].Categories (
                    Id uniqueidentifier NOT NULL PRIMARY KEY, ParentId uniqueidentifier NULL);
                CREATE TABLE [catalog].ProductCategories (
                    ProductId uniqueidentifier NOT NULL, CategoryId uniqueidentifier NOT NULL);
                CREATE TABLE [catalog].ProductImages (
                    Id uniqueidentifier NOT NULL PRIMARY KEY, ProductId uniqueidentifier NOT NULL,
                    ImagePath nvarchar(200) NULL, IsPrimary bit NOT NULL, SortOrder int NOT NULL, IsArchived bit NOT NULL);
                """);
            await connection.ExecuteAsync(
                """
                INSERT INTO [catalog].Brands (Id, Name) VALUES (@BrandA, N'Brand A');
                INSERT INTO [catalog].Categories (Id, ParentId)
                VALUES (@Level1, NULL), (@Level2, @Level1), (@Level3, @Level2), (@OtherRoot, NULL);
                INSERT INTO [catalog].Products (Id, Name, Sku, Barcode, BrandId, VendorID, Unit, IsActive)
                VALUES (@P1, N'A', N'AB_1', N'6261', @BrandA, @VendorA, N'Piece', 1),
                       (@P2, N'B', N'ABX1', N'06262', @BrandA, @VendorA, N'Piece', 1),
                       (@P3, N'C', N'CC-3', N'6263', @BrandA, @VendorB, N'Piece', 0),
                       (@P4, N'D', N'DD-4', N'', NULL, NULL, N'Carton', 1);
                INSERT INTO [catalog].ProductCategories (ProductId, CategoryId)
                VALUES (@P1, @Level1), (@P1, @Level2), (@P1, @Level3),
                       (@P2, @Level1), (@P3, @Level3), (@P4, @OtherRoot);
                """,
                new { BrandA, VendorA, VendorB, Level1, Level2, Level3, OtherRoot, P1 = P(1), P2 = P(2), P3 = P(3), P4 = P(4) });
        }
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

    /// <summary>Vendor A owns products 1 and 2. Vendor B owns 3 and also offers 1.</summary>
    private sealed class FakePricing : IPricingQueryApi
    {
        private static readonly PricingProductVendorOwner[] Offers =
            [new(P(1), VendorB), new(P(1), VendorA), new(P(2), VendorA), new(P(3), VendorB)];

        public Task<IReadOnlyList<Guid>> GetActiveProductIdsForVendorAsync(Guid vendorId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Guid>>([.. Offers.Where(offer => offer.VendorId == vendorId).Select(offer => offer.ProductId)]);
        public Task<IReadOnlyList<PricingProductVendorOwner>> GetActiveVendorOwnersAsync(IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<PricingProductVendorOwner>>([.. Offers.Where(offer => productIds.Contains(offer.ProductId))]);
        public Task<Result<IReadOnlyList<PricingVendorProfile>>> LookupVendorProfilesAsync(IReadOnlyCollection<Guid> vendorIds, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success<IReadOnlyList<PricingVendorProfile>>([.. vendorIds.Select(id => new PricingVendorProfile(id, id == VendorA ? "Z owner" : "B offer", null))]));

        public Task<IReadOnlyList<PricingVendorListPrice>> GetVendorListPricesAsync(IReadOnlyList<PricingVendorListPriceItem> items, Guid? vendorId = null, Guid? customerId = null, Guid? storeId = null, Guid userId = default, bool isVisitorSession = false, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<PricingVendorListPrice>> GetVendorListPricesAsync(IReadOnlyList<PricingVendorListPriceItem> items, Guid? vendorId, Guid? customerId, Guid? storeId, IReadOnlyCollection<Guid> allowedVendorBranchIds, Guid userId = default, bool isVisitorSession = false, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<PricingActiveBranchProduct>> GetActiveVendorOffersAsync(Guid vendorId, IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<Guid>> GetActiveProductIdsForBranchesAsync(IReadOnlyCollection<Guid> vendorBranchIds, IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<PricingBranchProductIdsLookup> GetActiveProductIdsForBranchAsync(Guid vendorBranchId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<PricingActiveBranchProduct>> GetActiveBranchProductsAsync(IReadOnlyCollection<Guid> vendorBranchIds, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<PricingActiveBranchProduct>> GetActiveBranchProductsAsync(IReadOnlyCollection<Guid> vendorBranchIds, IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<VendorLookup>> GetVendorsAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    private sealed class FakeStorage : IStorageProvider
    {
        public string ToPublicPath(string? relativePath) => relativePath ?? string.Empty;
        public string ToRelativePath(string? path) => path ?? string.Empty;
        public string? ResolveFolder(string folder) => folder;
        public Task<FileUploadResult> UploadAsync(string folder, Stream stream, string fileName, string contentType, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<FileUploadResult> UploadAsync(string folder, Stream stream, string fileName, string contentType, string subFolder, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<FileDownloadResult?> DownloadAsync(string folder, string fileName, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<bool> DeleteAsync(string folder, string fileName, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<bool> DeleteAsync(string relativePath, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<FileUrlResult?> GetUrlAsync(string folder, string fileName, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<bool> ExistsAsync(string relativePath, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<string?> MoveAsync(string sourceRelativePath, string destinationFolder, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
