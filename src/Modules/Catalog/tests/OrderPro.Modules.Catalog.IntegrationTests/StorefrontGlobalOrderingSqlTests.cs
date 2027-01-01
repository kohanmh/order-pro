using OrderPro.Modules.Catalog.Application.ProductStockAlerts.Queries;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.Modules.Catalog.Application.Products.Queries;
using System.Data.Common;
using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging.Abstractions;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetProducts;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetProductsByIds;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Identity.PublicApi;
using OrderPro.Modules.Inventory.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Catalog.IntegrationTests;

/// <summary>
/// Regression for the Stage category-ordering defect (page-local stock rank,
/// no stock rank at all for price sorts): the whole filtered result must be
/// ordered orderable → unavailable before paging, with
/// the selected sort inside each group, for a real SQL catalog.
/// </summary>
public sealed class StorefrontGlobalOrderingSqlTests
{
    private const int PageSize = 5;

    private static readonly Guid CustomerId = Guid.Parse("10000000-0000-0000-0000-0000000000c1");
    private static readonly Guid StoreId = Guid.Parse("10000000-0000-0000-0000-0000000000c2");
    private static readonly Guid UserId = Guid.Parse("10000000-0000-0000-0000-0000000000c3");
    private static readonly Guid BranchId = Guid.Parse("10000000-0000-0000-0000-0000000000b1");
    private static readonly Guid VendorId = Guid.Parse("10000000-0000-0000-0000-0000000000a1");
    private static readonly Guid UnassignedVendorId = Guid.Parse("10000000-0000-0000-0000-0000000000a2");
    private static readonly Guid CategoryId = Guid.Parse("10000000-0000-0000-0000-0000000000d1");
    private static readonly Guid OtherCategoryId = Guid.Parse("10000000-0000-0000-0000-0000000000d2");
    private static readonly Guid BrandA = Guid.Parse("10000000-0000-0000-0000-0000000000e1");
    private static readonly Guid BrandB = Guid.Parse("10000000-0000-0000-0000-0000000000e2");
    private static readonly Guid BrandC = Guid.Parse("10000000-0000-0000-0000-0000000000e3");
    private static readonly Guid BrandOff = Guid.Parse("10000000-0000-0000-0000-0000000000e4");

    private static Guid P(int number) => Guid.Parse($"20000000-0000-0000-0000-{number:D12}");

    // number, name, base price, brand, offered in the store branch, stock there
    private static readonly (int N, string Name, decimal Price, Guid Brand, bool Offered, bool? Stock)[] Fixture =
    [
        (1, "Milk A", 500, BrandA, true, true),
        (2, "Milk B", 100, BrandA, true, true),
        (3, "Cheese A", 900, BrandB, true, true),
        (4, "Cheese B", 900, BrandB, true, true),
        (5, "Yogurt", 300, BrandA, true, true),
        (6, "Butter", 700, BrandB, true, true),
        (7, "Cream", 200, BrandA, true, true),
        (8, "Kefir", 800, BrandB, true, true),
        (9, "AAA Cheap", 10, BrandA, true, false),
        (10, "ZZZ Pricey", 9999, BrandB, true, false),
        (11, "Milk C", 400, BrandA, true, false),
        (12, "Cheese C", 600, BrandB, true, false),
        // Positive stock only in another store's branch: still out of stock here.
        (13, "Yogurt Pro", 350, BrandA, true, false),
        // No inventory tracking row: ordering availability cannot be confirmed.
        (14, "Mystery", 450, BrandB, true, null),
        // The supplier is in the catalog but has not been activated for this store.
        (15, "Foreign", 250, BrandA, false, true),
        (17, "C One", 100, BrandC, true, false),
        (18, "C Two", 200, BrandC, true, false),
        // Inactive brand: its product can never pass the brand filter.
        (19, "Off Brand", 150, BrandOff, true, false)
    ];

    [Fact]
    public async Task By_ids_keeps_inactive_supplier_products_with_their_catalog_vendor()
    {
        await using Harness? harness = await Harness.CreateAsync();
        if (harness is null)
        {
            Assert.Skip("This check requires the local Catalog SQL test database.");
        }

        GetProductsByIdsQueryHandler handler = harness.CreateByIdsHandler();
        var request = new GetProductsByIdsQuery(
            [P(1), P(15)], CustomerId, StoreId, UserId, VendorIds: [VendorId, UnassignedVendorId]);
        Result<IReadOnlyList<GetProductsByIdsResponse>> result = await handler.Handle(
            request, TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Count);
        GetProductsByIdsResponse preview = Assert.Single(result.Value, card => card.Id == P(15));
        Assert.Equal(UnassignedVendorId, preview.VendorId);
        Assert.Equal(ProductAccessRequestState.ActivationRequired, preview.AccessRequestState);
        Assert.Null(preview.VendorProductId);

        Result<IReadOnlyList<GetProductsByIdsResponse>> selected = await handler.Handle(
            request with { VendorIds = [VendorId] }, TestContext.Current.CancellationToken);
        Assert.True(selected.IsSuccess);
        Assert.Equal(P(1), Assert.Single(selected.Value).Id);
    }

    [Fact]
    public async Task Global_stock_order_holds_for_default_and_price_sorts_across_pages()
    {
        await using Harness? harness = await Harness.CreateAsync();
        if (harness is null)
        {
            return;
        }

        GetProductsQueryHandler handler = harness.CreateHandler();

        await AssertGlobalOrderAsync(handler, sortBy: null, sortDirection: null,
            expected: [6, 3, 4, 7, 8, 1, 2, 5, 9, 17, 18, 12, 15, 11, 14, 19, 13, 10]);
        await AssertGlobalOrderAsync(handler, sortBy: "price", sortDirection: "asc",
            expected: [2, 7, 5, 1, 6, 8, 3, 4, 9, 17, 19, 18, 15, 13, 11, 14, 12, 10]);
        await AssertGlobalOrderAsync(handler, sortBy: "price", sortDirection: "desc",
            expected: [3, 4, 8, 6, 1, 5, 7, 2, 10, 12, 14, 11, 13, 15, 18, 19, 17, 9]);

        // Stock states reported on the cards match the ordering groups.
        PaginatedResult<GetProductsItemResponse> firstPage = await PageAsync(handler, 1, null, null, null);
        Assert.All(firstPage.Items, item => Assert.True(item.InStock));
    }

    [Fact]
    public async Task Vendor_selection_shows_catalog_products_without_an_active_offer_as_unavailable()
    {
        await using Harness? harness = await Harness.CreateAsync();
        if (harness is null)
        {
            Assert.Skip("This check requires the local Catalog SQL test database.");
        }

        GetProductsQueryHandler handler = harness.CreateHandler();
        var request = new GetProductsQuery(
            Page: 1, PageSize: 25, SearchTerm: "", CategorySlug: "cat-test",
            SortBy: null, SortDirection: null,
            CustomerId: CustomerId, StoreId: StoreId, UserId: UserId, VendorIds: [VendorId]);
        Result<PaginatedResult<GetProductsItemResponse>> selected = await handler.Handle(
            request, TestContext.Current.CancellationToken);

        Assert.True(selected.IsSuccess);
        Assert.Equal(Fixture.Length - 1, selected.Value.TotalCount);
        Assert.DoesNotContain(selected.Value.Items, item => item.Id == P(15));
        GetProductsItemResponse outOfStock = Assert.Single(selected.Value.Items, item => item.Id == P(9));
        Assert.False(outOfStock.InStock);
        Assert.Equal(ProductAccessRequestState.Active, outOfStock.AccessRequestState);

        Result<PaginatedResult<GetProductsItemResponse>> unassigned = await handler.Handle(
            request with { VendorIds = [UnassignedVendorId] }, TestContext.Current.CancellationToken);
        Assert.True(unassigned.IsSuccess);
        GetProductsItemResponse preview = Assert.Single(unassigned.Value.Items);
        Assert.Equal(P(15), preview.Id);
        Assert.False(preview.InStock);
        Assert.Equal(UnassignedVendorId, preview.VendorId);
        Assert.Null(preview.VendorProductId);
        Assert.Equal(ProductAccessRequestState.ActivationRequired, preview.AccessRequestState);

        Result<PaginatedResult<GetProductsItemResponse>> multiple = await handler.Handle(
            request with { VendorIds = [VendorId, UnassignedVendorId] }, TestContext.Current.CancellationToken);
        Assert.True(multiple.IsSuccess);
        Assert.Equal(Fixture.Length, multiple.Value.TotalCount);
        GetProductsItemResponse inactiveVendorProduct = Assert.Single(multiple.Value.Items, item => item.Id == P(15));
        Assert.Equal(UnassignedVendorId, inactiveVendorProduct.VendorId);
        Assert.Equal(ProductAccessRequestState.ActivationRequired, inactiveVendorProduct.AccessRequestState);
        Assert.All(multiple.Value.Items.Where(item => item.Id != P(15)),
            item => Assert.Equal(VendorId, item.VendorId));

        Result<PaginatedResult<GetProductsItemResponse>> all = await handler.Handle(
            request with { VendorIds = [] }, TestContext.Current.CancellationToken);
        Assert.True(all.IsSuccess);
        Assert.Equal(Fixture.Length, all.Value.TotalCount);
        Assert.Equal(ProductAccessRequestState.ActivationRequired,
            Assert.Single(all.Value.Items, item => item.Id == P(15)).AccessRequestState);

        Result<PaginatedResult<GetProductsItemResponse>> unknown = await handler.Handle(
            request with { VendorIds = [Guid.NewGuid()] }, TestContext.Current.CancellationToken);
        Assert.True(unknown.IsSuccess);
        Assert.Empty(unknown.Value.Items);
        Assert.Equal(0, unknown.Value.TotalCount);
    }

    [Fact]
    public async Task Brand_filters_compose_with_the_global_stock_order()
    {
        await using Harness? harness = await Harness.CreateAsync();
        if (harness is null)
        {
            return;
        }

        GetProductsQueryHandler handler = harness.CreateHandler();

        // One brand inside the category, including products awaiting vendor activation.
        await AssertGlobalOrderAsync(handler, sortBy: null, sortDirection: null, brandIds: [BrandA],
            expected: [7, 1, 2, 5, 9, 15, 11, 13]);
        // Several brands keep the same global order over the combined result.
        await AssertGlobalOrderAsync(handler, sortBy: null, sortDirection: null, brandIds: [BrandA, BrandB],
            expected: [6, 3, 4, 7, 8, 1, 2, 5, 9, 12, 15, 11, 14, 13, 10]);
        // An unknown ID does not disable the known brand filter.
        await AssertGlobalOrderAsync(handler, sortBy: null, sortDirection: null, brandIds: [BrandA, Guid.NewGuid()],
            expected: [7, 1, 2, 5, 9, 15, 11, 13]);
        // A brand whose products are all out of stock: valid empty-stock page.
        PaginatedResult<GetProductsItemResponse> allOut = await PageAsync(handler, 1, null, null, [BrandC]);
        Assert.Equal(2, allOut.TotalCount);
        Assert.All(allOut.Items, item => Assert.False(item.InStock));
        // Inactive brand never matches.
        PaginatedResult<GetProductsItemResponse> inactive = await PageAsync(handler, 1, null, null, [BrandOff]);
        Assert.Equal(0, inactive.TotalCount);
        Assert.Empty(inactive.Items);
        // Cleared brand filter restores the full category.
        await AssertGlobalOrderAsync(handler, sortBy: null, sortDirection: null, brandIds: [],
            expected: [6, 3, 4, 7, 8, 1, 2, 5, 9, 17, 18, 12, 15, 11, 14, 19, 13, 10]);
    }

    private static async Task AssertGlobalOrderAsync(
        GetProductsQueryHandler handler,
        string? sortBy,
        string? sortDirection,
        int[] expected,
        Guid[]? brandIds = null)
    {
        var concatenated = new List<GetProductsItemResponse>();
        for (int page = 1; page <= 10; page++)
        {
            PaginatedResult<GetProductsItemResponse> result =
                await PageAsync(handler, page, sortBy, sortDirection, brandIds);
            Assert.Equal(expected.Length, result.TotalCount);
            concatenated.AddRange(result.Items);
            if (result.Items.Count < PageSize)
            {
                break;
            }
        }

        Assert.Equal(expected.Length, concatenated.Count);
        Assert.Equal(
            expected.Select(P).ToArray(),
            concatenated.Select(item => item.Id).ToArray());

        Assert.All(concatenated, item => Assert.NotNull(item.InStock));
        int[] groups = [.. concatenated.Select(item => item.InStock == true ? 0 : 1)];
        Assert.Equal(groups.Order().ToArray(), groups);
        Assert.Equal(concatenated.Count, concatenated.Select(item => item.Id).Distinct().Count());
    }

    private static async Task<PaginatedResult<GetProductsItemResponse>> PageAsync(
        GetProductsQueryHandler handler,
        int page,
        string? sortBy,
        string? sortDirection,
        Guid[]? brandIds)
    {
        Result<PaginatedResult<GetProductsItemResponse>> result = await handler.Handle(
            new GetProductsQuery(
                Page: page,
                PageSize: PageSize,
                SearchTerm: string.Empty,
                CategorySlug: "cat-test",
                SortBy: sortBy,
                SortDirection: sortDirection,
                CustomerId: CustomerId,
                StoreId: StoreId,
                UserId: UserId,
                BrandIds: brandIds),
            TestContext.Current.CancellationToken);
        Assert.True(result.IsSuccess);
        return result.Value;
    }

    private sealed class Harness : IAsyncDisposable
    {
        private readonly string _databaseName;
        private readonly SqlConnection _master;
        private readonly ServiceProvider _queryServices;
        private readonly AsyncServiceScope _queryScope;

        private Harness(string connectionString, string databaseName, SqlConnection master)
        {
            _databaseName = databaseName;
            _master = master;
            _queryServices = CatalogQueryTestServices.Create(new SqlFactory(connectionString), connectionString);
            _queryScope = _queryServices.CreateAsyncScope();
        }

        public static async Task<Harness?> CreateAsync()
        {
            string? configured = Environment.GetEnvironmentVariable("ORDERPRO_CATALOG_COUNT_TEST_SQLSERVER");
            if (string.IsNullOrWhiteSpace(configured))
            {
                Assert.Skip("ORDERPRO_CATALOG_COUNT_TEST_SQLSERVER is not set. This check needs a local SQL Server.");
                return null;
            }

            CancellationToken cancellationToken = TestContext.Current.CancellationToken;
            var masterBuilder = new SqlConnectionStringBuilder(configured) { InitialCatalog = "master" };
            string databaseName = $"OrderPro_Ordering_{Guid.NewGuid():N}";
            var testBuilder = new SqlConnectionStringBuilder(masterBuilder.ConnectionString)
            {
                InitialCatalog = databaseName
            };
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

        public GetProductsQueryHandler CreateHandler() => new(
            _queryScope.ServiceProvider.GetRequiredService<IProductListingQueryRepository>(),
            _queryScope.ServiceProvider.GetRequiredService<IProductCardQueryRepository>(),
            new FakeIdentity(),
            new FakeCustomers(),
            new FakeCustomers(),
            new FakePricing(),
            new FakeStorefrontPricing(),
            new FakeInventory(),
            new FakeProductStockAlerts(),
            new FakeStorage(),
            NullLogger<GetProductsQueryHandler>.Instance);

        public GetProductsByIdsQueryHandler CreateByIdsHandler() => new(
            _queryScope.ServiceProvider.GetRequiredService<IProductCardQueryRepository>(), new FakeCustomers(), new FakeCustomers(), new FakePricing(),
            new FakeStorefrontPricing(), new FakeInventory(), new FakeProductStockAlerts(), new FakeStorage());

        public async ValueTask DisposeAsync()
        {
            await _queryScope.DisposeAsync();
            await _queryServices.DisposeAsync();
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
                    Slug nvarchar(100) NULL, Sku nvarchar(40) NOT NULL, Barcode nvarchar(40) NOT NULL,
                    SearchName nvarchar(100) NOT NULL, BrandId uniqueidentifier NULL, VendorID uniqueidentifier NULL,
                    TaxRateId uniqueidentifier NULL, Description nvarchar(200) NULL,
                    Unit nvarchar(20) NOT NULL, MinOrderQuantity int NOT NULL,
                    MaxOrderQuantity int NOT NULL, PackSize int NOT NULL,
                    PiecesPerCarton int NOT NULL, BasePrice decimal(18,2) NOT NULL,
                    IsActive bit NOT NULL, IsFeatured bit NOT NULL, SortOrder int NOT NULL,
                    UpdatedAtUtc datetime2 NOT NULL);
                CREATE TABLE [catalog].Brands (
                    Id uniqueidentifier NOT NULL PRIMARY KEY, Name nvarchar(100) NOT NULL,
                    Slug nvarchar(100) NOT NULL, LatinName nvarchar(100) NULL,
                    ImagePath nvarchar(200) NULL, Priority int NOT NULL,
                    SearchName nvarchar(100) NOT NULL, IsActive bit NOT NULL, IsFavourite bit NOT NULL);
                CREATE TABLE [catalog].Categories (
                    Id uniqueidentifier NOT NULL PRIMARY KEY, Name nvarchar(100) NOT NULL,
                    Slug nvarchar(100) NULL, SearchName nvarchar(100) NOT NULL DEFAULT N'',
                    ParentId uniqueidentifier NULL,
                    ImagePath nvarchar(200) NULL, SortOrder int NOT NULL,
                    TaxRateId uniqueidentifier NULL, IsActive bit NOT NULL);
                CREATE TABLE [catalog].ProductCategories (
                    ProductId uniqueidentifier NOT NULL, CategoryId uniqueidentifier NOT NULL);
                CREATE TABLE [catalog].ProductAudienceRestrictions (
                    ProductId uniqueidentifier NOT NULL, Kind nvarchar(40) NOT NULL,
                    AudienceId uniqueidentifier NOT NULL);
                CREATE TABLE [catalog].TaxRates (
                    Id uniqueidentifier NOT NULL PRIMARY KEY, Name nvarchar(100) NOT NULL,
                    [Percent] decimal(9,4) NOT NULL, IsDefault bit NOT NULL,
                    IsActive bit NOT NULL, CreatedAtUtc datetime2 NOT NULL);
                CREATE TABLE [catalog].ProductImages (
                    Id uniqueidentifier NOT NULL PRIMARY KEY, ProductId uniqueidentifier NOT NULL,
                    ImagePath nvarchar(200) NULL, AltText nvarchar(100) NULL,
                    IsPrimary bit NOT NULL, SortOrder int NOT NULL, IsArchived bit NOT NULL);
                CREATE TABLE [catalog].WishlistItems (
                    UserId uniqueidentifier NOT NULL, ProductId uniqueidentifier NOT NULL);
                """);
            await connection.ExecuteAsync(
                """
                INSERT INTO [catalog].Brands (Id, Name, Slug, LatinName, ImagePath, Priority, SearchName, IsActive, IsFavourite)
                VALUES (@A, N'Brand A', N'brand-a', NULL, NULL, 0, N'brand a', 1, 0),
                       (@B, N'Brand B', N'brand-b', NULL, NULL, 0, N'brand b', 1, 0),
                       (@C, N'Brand C', N'brand-c', NULL, NULL, 0, N'brand c', 1, 0),
                       (@Off, N'Brand Off', N'brand-off', NULL, NULL, 0, N'brand off', 0, 0);
                INSERT INTO [catalog].Categories (Id, Name, Slug, ParentId, ImagePath, SortOrder, TaxRateId, IsActive)
                VALUES (@Cat, N'Cat', N'cat-test', NULL, NULL, 0, NULL, 1),
                       (@Other, N'Other', N'other-test', NULL, NULL, 0, NULL, 1);
                """,
                new { A = BrandA, B = BrandB, C = BrandC, Off = BrandOff, Cat = CategoryId, Other = OtherCategoryId });
            foreach ((int n, string name, decimal price, Guid brand, bool _, bool? _) in Fixture)
            {
                await connection.ExecuteAsync(
                    """
                    INSERT INTO [catalog].Products
                        (Id, Name, Slug, Sku, Barcode, SearchName, BrandId, VendorID, TaxRateId, Description, Unit,
                         MinOrderQuantity, MaxOrderQuantity, PackSize, PiecesPerCarton, BasePrice,
                         IsActive, IsFeatured, SortOrder, UpdatedAtUtc)
                    VALUES (@Id, @Name, NULL, @Sku, '', @Name, @Brand, @VendorId, NULL, NULL, N'piece',
                            1, 1000, 1, 1, @Price, 1, 0, 0, '2026-01-01');
                    INSERT INTO [catalog].ProductCategories (ProductId, CategoryId) VALUES (@Id, @Cat);
                    """,
                    new { Id = P(n), Name = name, Sku = $"SKU-{n}", Brand = brand,
                        VendorId = n == 15 ? UnassignedVendorId : VendorId, Price = price, Cat = CategoryId });
            }

            // Brand-A product in another category: brand must not pull it in.
            await connection.ExecuteAsync(
                """
                INSERT INTO [catalog].Products
                    (Id, Name, Slug, Sku, Barcode, SearchName, BrandId, TaxRateId, Description, Unit,
                     MinOrderQuantity, MaxOrderQuantity, PackSize, PiecesPerCarton, BasePrice,
                     IsActive, IsFeatured, SortOrder, UpdatedAtUtc)
                VALUES (@Id, N'OtherCat A', NULL, 'SKU-16', '', N'OtherCat A', @Brand, NULL, NULL, N'piece',
                        1, 1000, 1, 1, 150, 1, 0, 0, '2026-01-01');
                INSERT INTO [catalog].ProductCategories (ProductId, CategoryId) VALUES (@Id, @Other);
                """,
                new { Id = P(16), Brand = BrandA, Other = OtherCategoryId });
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

    private sealed class FakeIdentity : IIdentityCategoryGrantApi
    {
        public Task<Result<IdentityProductCategoryGrant>> GetUserProductCategoryGrantAsync(
            Guid userId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success(new IdentityProductCategoryGrant(false, [])));
    }

    private sealed class FakeCustomers : ICustomerStoreAccessApi, ICustomerDirectoryApi
    {
        Task<bool> ICustomerStoreAccessApi.CanAccessStoreOrderHistoryAsync(
            Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken) =>
            Task.FromResult(false);

        Task<Result<IReadOnlyList<Guid>>> ICustomerStoreAccessApi.GetOrderableVendorBranchIdsAsync(
            Guid userId,
            Guid customerId,
            Guid storeId,
            bool delegated,
            CancellationToken cancellationToken) =>
            Task.FromResult(Result.Failure<IReadOnlyList<Guid>>(
                Error.Problem("Customers.OrderableBranchesUnavailable", "Orderable branches are not available.")));

        Task<Result<IReadOnlyList<CustomerOrderableBranch>>> ICustomerStoreAccessApi.GetOrderableBranchesAsync(
            Guid userId,
            Guid customerId,
            Guid storeId,
            bool delegated,
            CancellationToken cancellationToken) =>
            Task.FromResult(Result.Failure<IReadOnlyList<CustomerOrderableBranch>>(
                Error.Problem("Customers.OrderableBranchesUnavailable", "Orderable branches are not available.")));

        Task<Result> ICustomerStoreAccessApi.EnsurePricingScopeAsync(
            Guid? customerId,
            Guid? storeId,
            Guid userId,
            CancellationToken cancellationToken) =>
            Task.FromResult(Result.Failure(
                Error.Problem("Customers.PricingScopeUnavailable", "Pricing scope is not available.")));

        Task<bool> ICustomerStoreAccessApi.CanAccessFinancialScopeAsync(
            Guid userId,
            Guid customerId,
            CancellationToken cancellationToken) =>
            Task.FromResult(false);

        Task<CustomerDiscountAudienceLookup> ICustomerStoreAccessApi.GetDiscountAudienceAsync(
            Guid userId,
            Guid customerId,
            Guid? storeId,
            bool delegated,
            CancellationToken cancellationToken) =>
            Task.FromResult(new CustomerDiscountAudienceLookup(false, null));

        Task<Result<bool>> ICustomerStoreAccessApi.CheckStoreAccessAsync(
            Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        Task<Result<bool>> ICustomerStoreAccessApi.ValidateActiveResourceScopeAsync(
            Guid customerId, Guid? storeId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        Task<Result<CustomerStorefrontAudience>> ICustomerStoreAccessApi.GetStorefrontAudienceForUserAsync(
            Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        Task<Result<CustomerDiscountCategories>> ICustomerStoreAccessApi.GetDiscountCategoriesAsync(
            Guid userId, Guid customerId, Guid? storeId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        Task<Result<VendorBranchAccessRequestStatus?>> ICustomerStoreAccessApi.LookupVendorBranchAccessRequestStatusAsync(
            Guid storeId, Guid customerId, Guid vendorId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        Task<Result> ICustomerDirectoryApi.EnsureRegisteredCustomerAsync(
            Guid userId,
            string firstName,
            string lastName,
            string mobile,
            string nationalCode,
            CancellationToken cancellationToken) =>
            Task.FromResult(Result.Failure(
                Error.Problem("Customers.RegistrationUnavailable", "Customer registration is not available.")));

        Task<IReadOnlyDictionary<Guid, string>> ICustomerDirectoryApi.GetStoreNamesAsync(
            IReadOnlyList<Guid> storeIds,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyDictionary<Guid, string>>(new Dictionary<Guid, string>());

        Task<IReadOnlyList<Guid>> ICustomerDirectoryApi.FindNearbyActiveStoreIdsAsync(
            Guid originStoreId,
            double radiusKilometers,
            int maxCandidates,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Guid>>([]);

        Task<Result<IReadOnlyDictionary<Guid, string>>> ICustomerDirectoryApi.LookupCustomerNamesAsync(
            IReadOnlyList<Guid> customerIds, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        Task<Result<IReadOnlyDictionary<Guid, string>>> ICustomerDirectoryApi.LookupStoreNamesAsync(
            IReadOnlyList<Guid> storeIds, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        Task<Result<IReadOnlyList<Guid>>> ICustomerDirectoryApi.LookupStoreVendorBranchIdsAsync(
            Guid storeId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<VendorBranchAccessRequestStatus?> GetLatestVendorBranchAccessRequestStatusAsync(
            Guid storeId, Guid customerId, Guid vendorId, CancellationToken cancellationToken = default) =>
            Task.FromResult<VendorBranchAccessRequestStatus?>(null);

        public Task<IReadOnlyList<Guid>> GetAssignedVendorIdsForStoreAsync(
            Guid storeId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Guid>>([VendorId]);

        public Task<CustomerStorefrontAudienceLookup> GetStorefrontAudienceAsync(
            Guid userId,
            Guid customerId,
            Guid storeId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new CustomerStorefrontAudienceLookup(
                CustomerStorefrontAudienceStatus.Accessible,
                new CustomerStorefrontAudience(customerId, storeId, [], [])));

        public Task<bool> IsVendorAssignedToStoreAsync(
            Guid storeId,
            Guid vendorId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(true);

        public Task<IReadOnlyList<Guid>> GetStoreVendorBranchIdsAsync(Guid storeId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<bool> IsStoreAccessibleAsync(Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<Guid>> GetAssignedCustomerCategoryIdsAsync(Guid customerId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<Guid>> GetAssignedStoreCategoryIdsAsync(Guid storeId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyDictionary<Guid, string>> GetCustomerNamesAsync(IReadOnlyList<Guid> customerIds, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyDictionary<Guid, string>> GetCustomerCategoryNamesAsync(IReadOnlyList<Guid> customerCategoryIds, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyDictionary<Guid, string>> GetStoreCategoryNamesAsync(IReadOnlyList<Guid> storeCategoryIds, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    private sealed class FakePricing : IPricingQueryApi, IPricingImportApi
    {
        public Task<IReadOnlyList<PricingVendorListPrice>> GetVendorListPricesAsync(
            IReadOnlyList<PricingVendorListPriceItem> items,
            Guid? vendorId = null,
            Guid? customerId = null,
            Guid? storeId = null,
            Guid userId = default,
            bool isVisitorSession = false,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<PricingVendorListPrice>>([]);

        public Task<IReadOnlyList<PricingVendorListPrice>> GetVendorListPricesAsync(
            IReadOnlyList<PricingVendorListPriceItem> items,
            Guid? vendorId,
            Guid? customerId,
            Guid? storeId,
            IReadOnlyCollection<Guid> allowedVendorBranchIds,
            Guid userId = default,
            bool isVisitorSession = false,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<PricingVendorListPrice>>([]);

        public Task<IReadOnlyList<Guid>> GetActiveProductIdsForVendorAsync(Guid vendorId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<PricingActiveBranchProduct>> GetActiveVendorOffersAsync(Guid vendorId, IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<Guid>> GetActiveProductIdsForBranchesAsync(IReadOnlyCollection<Guid> vendorBranchIds, IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<PricingBranchProductIdsLookup> GetActiveProductIdsForBranchAsync(Guid vendorBranchId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<PricingActiveBranchProduct>> GetActiveBranchProductsAsync(IReadOnlyCollection<Guid> vendorBranchIds, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<PricingActiveBranchProduct>> GetActiveBranchProductsAsync(IReadOnlyCollection<Guid> vendorBranchIds, IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<VendorLookup>> GetVendorsAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<VendorLookup>>(
                [new(VendorId, "A", "Assigned", true), new(UnassignedVendorId, "B", "Unassigned", false)]);

        public Task<IReadOnlyList<Guid>> GetActiveVendorIdsAsync(
            IReadOnlyCollection<Guid> vendorIds, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Guid>>([.. vendorIds.Where(id => id == VendorId)]);
    
        public Task<ImportPricingVendorPricesResponse> ImportVendorPricesAsync(ImportPricingVendorPricesRequest request, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<ImportPricingVendorProductsResponse> ImportVendorProductsAsync(ImportPricingVendorProductsRequest request, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    private sealed class FakeStorefrontPricing : IStorefrontProductPricing
    {
        private static HashSet<Guid> OfferedIds =>
            [.. Fixture.Where(row => row.Offered).Select(row => P(row.N)), P(16)];

        public Task<Result<Guid[]>> EligibleProductIdsAsync(
            Guid storeId,
            Guid? vendorId,
            Guid? visitorVendorBranchId,
            IReadOnlyCollection<Guid>? productIds,
            IReadOnlySet<Guid>? visitorProductIds,
            CancellationToken cancellationToken)
        {
            IEnumerable<Guid> eligible = OfferedIds;
            if (productIds is not null)
            {
                eligible = eligible.Where(productIds.Contains);
            }

            if (visitorProductIds is not null)
            {
                eligible = eligible.Where(visitorProductIds.Contains);
            }

            return Task.FromResult(Result.Success(eligible.ToArray()));
        }

        public Task<Result<StoreProductScope>> ResolveScopeAsync(
            Guid storeId,
            Guid? vendorId,
            Guid? visitorVendorBranchId,
            IReadOnlyCollection<Guid>? productIds,
            IReadOnlySet<Guid>? visitorProductIds,
            CancellationToken cancellationToken)
        {
            Guid[] ids = OfferedIds
                .Where(id => productIds is null || productIds.Contains(id))
                .Where(id => visitorProductIds is null || visitorProductIds.Contains(id))
                .ToArray();
            var scope = new StoreProductScope(
                ids,
                [new StoreBranchProducts(BranchId, ids)],
                [
                    .. ids.Select(id => new StoreProductOffer(
                        VendorId,
                        BranchId,
                        id,
                        Guid.Parse($"30000000-0000-0000-0000-{id.ToString("N")[20..]}"),
                        null))
                ]);
            return Task.FromResult(Result.Success(scope));
        }

        public Task<IReadOnlyList<ProductCardResponse>> ApplyAsync(
            IReadOnlyList<ProductCardResponse> products,
            CatalogStorefrontContext? storefront,
            StoreProductScope scope,
            Guid customerId,
            Guid storeId,
            Guid? vendorId,
            IReadOnlyDictionary<Guid, int>? quantities,
            CancellationToken cancellationToken) =>
            Task.FromResult(StorefrontProductPricing.CompleteOfferDetails(
                products.Where(product => scope.ProductIds.Contains(product.Id)).ToArray(), scope));
    }

    private sealed class FakeInventory : IInventoryAvailabilityApi
    {
        public Task<IReadOnlyDictionary<Guid, bool>> GetPositiveStockMapAsync(
            Guid storeId,
            IReadOnlyList<InventoryBranchProductScope> branchProducts,
            CancellationToken cancellationToken = default)
        {
            var map = new Dictionary<Guid, bool>();
            foreach (InventoryBranchProductScope scope in branchProducts)
            {
                // Only the store's branch scope may be consulted.
                Assert.Equal(BranchId, scope.VendorBranchId);
                foreach (Guid productId in scope.ProductIds)
                {
                    (int N, string Name, decimal Price, Guid Brand, bool Offered, bool? Stock) row =
                        Fixture.First(item => P(item.N) == productId);
                    if (row.Stock is bool available)
                    {
                        map[productId] = available;
                    }
                }
            }

            return Task.FromResult<IReadOnlyDictionary<Guid, bool>>(map);
        }

        public Task<Result<decimal>> GetAvailableQuantityAsync(
            Guid productId,
            Guid storeId,
            Guid? vendorBranchId = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success(0m));
    }

    private sealed class FakeProductStockAlerts : IProductStockAlertQueryRepository
    {
        public Task<IReadOnlySet<Guid>> GetPendingVendorProductIdsAsync(Guid userId, Guid customerId,
            Guid storeId, IReadOnlyCollection<Guid> vendorProductIds,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlySet<Guid>>(new HashSet<Guid>());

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
