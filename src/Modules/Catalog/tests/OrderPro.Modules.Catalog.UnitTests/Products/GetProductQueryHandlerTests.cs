using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Catalog.Application.ProductStockAlerts.Queries;
using Microsoft.Extensions.Logging.Abstractions;
using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.Modules.Catalog.Application.Products.Queries;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetProducts;
using Microsoft.AspNetCore.Http;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Catalog.Application.Abstractions.Pricing;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetProduct;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Inventory.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Catalog.UnitTests.Products;

public sealed class GetProductQueryHandlerTests
{
    private static readonly Guid ProductId = Guid.Parse("9bd99883-a077-43e6-8e59-97c9f04a3854");
    private static readonly Guid CustomerId = Guid.Parse("4ca3af39-a1fb-4902-b7f4-6ecfc2ccc769");
    private static readonly Guid StoreId = Guid.Parse("be59bda7-c8f1-440f-bad0-c7467a149e5a");
    private static readonly Guid UserId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid VendorId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly Guid VendorBranchId = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");
    private static readonly Guid VendorProductId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");
    private static readonly Guid PriceId = Guid.Parse("eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee");

    [Fact]
    public async Task Missing_customer_is_400_and_does_not_price()
    {
        RecordingPricingApi prices = new();
        Result<GetProductItemResponse> result = await Handle(prices, Guid.Empty, StoreId, AllowStore());

        AssertProblem(result, 400, ProductErrors.ContextRequired.Code);
        Assert.Equal(0, prices.Calls);
    }

    [Fact]
    public async Task Missing_store_is_400_and_does_not_price()
    {
        RecordingPricingApi prices = new();
        Result<GetProductItemResponse> result = await Handle(prices, CustomerId, Guid.Empty, AllowStore());

        AssertProblem(result, 400, ProductErrors.ContextRequired.Code);
        Assert.Equal(0, prices.Calls);
    }

    [Fact]
    public async Task Missing_context_is_not_an_internal_null_failure()
    {
        Result<GetProductItemResponse> result = await Handle(new RecordingPricingApi(), Guid.Empty, Guid.Empty, AllowStore());

        Assert.NotEqual(Error.NullValue.Code, result.Error.Code);
        Assert.NotEqual(StatusCodes.Status500InternalServerError, StatusOf(result));
    }

    [Fact]
    public async Task Unknown_customer_is_404_and_does_not_price()
    {
        RecordingPricingApi prices = new();
        Result<GetProductItemResponse> result = await Handle(
            prices,
            CustomerId,
            StoreId,
            new FakeCustomerApi(CustomerStorefrontAudienceStatus.CustomerNotFound));

        AssertProblem(result, 404, ProductErrors.CustomerNotFound(CustomerId).Code);
        Assert.Equal(0, prices.Calls);
    }

    [Fact]
    public async Task Store_outside_customer_is_400_and_does_not_price()
    {
        RecordingPricingApi prices = new();
        Result<GetProductItemResponse> result = await Handle(
            prices,
            CustomerId,
            StoreId,
            new FakeCustomerApi(CustomerStorefrontAudienceStatus.StoreNotAllowed));

        AssertProblem(result, 400, ProductErrors.StoreNotAllowed.Code);
        Assert.Equal(0, prices.Calls);
    }

    [Fact]
    public async Task Valid_context_reads_the_catalog_product_before_pricing()
    {
        RecordingPricingApi prices = new();
        InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Handle(prices, CustomerId, StoreId, AllowStore()));

        Assert.Equal("catalog-read", error.Message);
        Assert.Equal(0, prices.Calls);
    }

    [Fact]
    public async Task Unknown_product_error_is_404()
    {
        var result = Result.Failure<GetProductItemResponse>(ProductErrors.NotFound(ProductId));

        AssertProblem(result, 404, "Products.NotFound");
    }

    [Fact]
    public async Task Empty_scope_asks_pricing_for_the_base_list_not_a_customer_scope()
    {
        RecordingPricingApi prices = new();
        ProductCardResponse card = new()
        {
            Id = ProductId,
            Price = 1000m,
            BasePrice = 1000m,
            FirstValidOrderQuantity = 1,
            PiecesPerCarton = 1,
            Categories = []
        };

        await ProductCardVendorPrices.ApplyAsync(
            prices,
            [card],
            vendorId: null,
            customerId: Guid.Empty,
            storeId: Guid.Empty,
            CancellationToken.None);

        Assert.Equal(1, prices.Calls);
        Assert.Null(prices.SeenCustomerId);
        Assert.Null(prices.SeenStoreId);
    }

    [Fact]
    public void Detail_response_exposes_selected_offer_identity()
    {
        ProductCardResponse card = new()
        {
            Id = ProductId,
            ListedVendorId = VendorId,
            ListedVendorBranchId = VendorBranchId,
            ListedVendorProductId = VendorProductId,
            ListedPriceId = PriceId,
            ListedPriceSource = StorefrontPriceSources.VendorPrice
        };

        var response = GetProductItemResponse.From(card);

        Assert.Equal(VendorId, response.VendorId);
        Assert.Equal(VendorBranchId, response.VendorBranchId);
        Assert.Equal(VendorProductId, response.VendorProductId);
        Assert.Equal(PriceId, response.PriceId);
        Assert.Equal(StorefrontPriceSources.VendorPrice, response.PriceSource);
    }

    private static FakeCustomerApi AllowStore() => new();

    private static async Task<Result<GetProductItemResponse>> Handle(
        RecordingPricingApi prices,
        Guid customerId,
        Guid storeId,
        FakeCustomerApi customerApi)
    {
        GetProductQueryHandler handler = new(
            new ThrowingProductCards(),
            customerApi,
            customerApi,
            prices,
            new StorefrontProductPricing(customerApi, prices, new UnusedCatalogApi(), new UnusedPreview()),
            new FakeInventoryApi(),
            new FakeProductStockAlerts(),
            new UnusedStorage(),
            NullLogger<GetProductQueryHandler>.Instance);
        return await handler.Handle(
            new GetProductQuery(ProductId, customerId, storeId, UserId),
            CancellationToken.None);
    }

    private static void AssertProblem(Result<GetProductItemResponse> result, int status, string code)
    {
        Assert.True(result.IsFailure);
        Assert.Equal(code, result.Error.Code);
        Assert.Equal(status, StatusOf(result));
    }

    private static int? StatusOf(Result<GetProductItemResponse> result)
    {
        IResult http = ApiResults.Problem(result);
        return (http as IStatusCodeHttpResult)?.StatusCode;
    }

    private sealed class FakeCustomerApi(
        CustomerStorefrontAudienceStatus storefrontStatus = CustomerStorefrontAudienceStatus.Accessible) : ICustomerStoreAccessApi, ICustomerDirectoryApi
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

        Task<VendorBranchAccessRequestStatus?> ICustomerStoreAccessApi.GetLatestVendorBranchAccessRequestStatusAsync(
            Guid storeId,
            Guid customerId,
            Guid vendorId,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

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

        Task<IReadOnlyList<Guid>> ICustomerDirectoryApi.GetAssignedVendorIdsForStoreAsync(
            Guid storeId,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Guid>>([]);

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

        public Task<IReadOnlyList<Guid>> GetStoreVendorBranchIdsAsync(
            Guid storeId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Guid>>([VendorBranchId]);

        public Task<bool> IsVendorAssignedToStoreAsync(
            Guid storeId,
            Guid vendorId,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<bool> IsStoreAccessibleAsync(
            Guid userId,
            Guid customerId,
            Guid storeId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(true);

        public Task<CustomerStorefrontAudienceLookup> GetStorefrontAudienceAsync(
            Guid userId,
            Guid customerId,
            Guid storeId,
            CancellationToken cancellationToken = default)
        {
            CustomerStorefrontAudience? audience = storefrontStatus == CustomerStorefrontAudienceStatus.Accessible
                ? new CustomerStorefrontAudience(customerId, storeId, [], [])
                : null;
            return Task.FromResult(new CustomerStorefrontAudienceLookup(storefrontStatus, audience));
        }

        public Task<IReadOnlyList<Guid>> GetAssignedCustomerCategoryIdsAsync(
            Guid customerId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Guid>>([]);

        public Task<IReadOnlyList<Guid>> GetAssignedStoreCategoryIdsAsync(
            Guid storeId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Guid>>([]);

        public Task<IReadOnlyDictionary<Guid, string>> GetCustomerNamesAsync(
            IReadOnlyList<Guid> customerIds,
            CancellationToken cancellationToken = default) => EmptyNames();

        public Task<IReadOnlyDictionary<Guid, string>> GetCustomerCategoryNamesAsync(
            IReadOnlyList<Guid> customerCategoryIds,
            CancellationToken cancellationToken = default) => EmptyNames();

        public Task<IReadOnlyDictionary<Guid, string>> GetStoreCategoryNamesAsync(
            IReadOnlyList<Guid> storeCategoryIds,
            CancellationToken cancellationToken = default) => EmptyNames();

        private static Task<IReadOnlyDictionary<Guid, string>> EmptyNames() =>
            Task.FromResult<IReadOnlyDictionary<Guid, string>>(new Dictionary<Guid, string>());
    }

    private sealed class RecordingPricingApi : IPricingQueryApi, IPricingImportApi
    {
        public int Calls { get; private set; }

        public Guid? SeenCustomerId { get; private set; }

        public Guid? SeenStoreId { get; private set; }

        public Task<ImportPricingVendorProductsResponse> ImportVendorProductsAsync(
            ImportPricingVendorProductsRequest request,
            CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("vendor-products-import");

        public Task<ImportPricingVendorPricesResponse> ImportVendorPricesAsync(
            ImportPricingVendorPricesRequest request,
            CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("vendor-prices-import");

        public Task<IReadOnlyList<VendorLookup>> GetVendorsAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<VendorLookup>>([]);

        public Task<IReadOnlyList<PricingVendorListPrice>> GetVendorListPricesAsync(
            IReadOnlyList<PricingVendorListPriceItem> items,
            Guid? vendorId = null,
            Guid? customerId = null,
            Guid? storeId = null,
            Guid userId = default,
            bool isVisitorSession = false,
            CancellationToken cancellationToken = default)
        {
            Calls++;
            SeenCustomerId = customerId;
            SeenStoreId = storeId;
            return Task.FromResult<IReadOnlyList<PricingVendorListPrice>>([]);
        }

        public Task<IReadOnlyList<PricingVendorListPrice>> GetVendorListPricesAsync(
            IReadOnlyList<PricingVendorListPriceItem> items,
            Guid? vendorId,
            Guid? customerId,
            Guid? storeId,
            IReadOnlyCollection<Guid> allowedVendorBranchIds,
            Guid userId = default,
            bool isVisitorSession = false,
            CancellationToken cancellationToken = default)
        {
            Calls++;
            SeenCustomerId = customerId;
            SeenStoreId = storeId;
            return Task.FromResult<IReadOnlyList<PricingVendorListPrice>>([]);
        }

        public Task<IReadOnlyList<Guid>> GetActiveProductIdsForBranchesAsync(
            IReadOnlyCollection<Guid> vendorBranchIds,
            IReadOnlyCollection<Guid> productIds,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Guid>>([ProductId]);

        public Task<IReadOnlyList<Guid>> GetActiveProductIdsForVendorAsync(
            Guid vendorId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Guid>>([ProductId]);

        public Task<IReadOnlyList<PricingActiveBranchProduct>> GetActiveVendorOffersAsync(
            Guid vendorId,
            IReadOnlyCollection<Guid> productIds,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<PricingBranchProductIdsLookup> GetActiveProductIdsForBranchAsync(
            Guid vendorBranchId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new PricingBranchProductIdsLookup(true, [ProductId]));

        public Task<IReadOnlyList<PricingActiveBranchProduct>> GetActiveBranchProductsAsync(
            IReadOnlyCollection<Guid> vendorBranchIds,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<PricingActiveBranchProduct>>(
                [new PricingActiveBranchProduct(VendorId, VendorBranchId, ProductId)]);

        public Task<IReadOnlyList<PricingActiveBranchProduct>> GetActiveBranchProductsAsync(
            IReadOnlyCollection<Guid> vendorBranchIds,
            IReadOnlyCollection<Guid> productIds,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<PricingActiveBranchProduct>>(
                [new PricingActiveBranchProduct(VendorId, VendorBranchId, ProductId)]);
    }

    private sealed class FakeInventoryApi : IInventoryAvailabilityApi
    {
        public Task<IReadOnlyDictionary<Guid, bool>> GetPositiveStockMapAsync(
            Guid storeId,
            IReadOnlyList<InventoryBranchProductScope> branchProducts,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyDictionary<Guid, bool>>(new Dictionary<Guid, bool>());
    }

    private sealed class FakeProductStockAlerts : IProductStockAlertQueryRepository
    {
        public Task<IReadOnlySet<Guid>> GetPendingVendorProductIdsAsync(
            Guid userId,
            Guid customerId,
            Guid storeId,
            IReadOnlyCollection<Guid> vendorProductIds,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlySet<Guid>>(new HashSet<Guid>());

    }

    private sealed class UnusedPreview : IProductPricePreview
    {
        public Task<Result<IReadOnlyList<CatalogPricePreviewResult>>> PreviewManyAsync(
            IReadOnlyList<CatalogPricePreviewItem> items,
            Guid? customerId,
            IReadOnlyList<Guid> customerCategoryIds,
            IReadOnlyList<Guid> storeCategoryIds,
            Guid? vendorId,
            CancellationToken cancellationToken) =>
            throw new InvalidOperationException("preview");
    }

    private sealed class UnusedStorage : IStorageProvider
    {
        public Task<FileUploadResult> UploadAsync(string folder, Stream stream, string fileName, string contentType, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("storage");

        public Task<FileUploadResult> UploadAsync(string folder, Stream stream, string fileName, string contentType, string subFolder, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("storage");

        public Task<FileDownloadResult?> DownloadAsync(string folder, string fileName, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("storage");

        public Task<bool> DeleteAsync(string folder, string fileName, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("storage");

        public Task<bool> DeleteAsync(string relativePath, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("storage");

        public Task<FileUrlResult?> GetUrlAsync(string folder, string fileName, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("storage");

        public string? ResolveFolder(string folder) => throw new InvalidOperationException("storage");

        public Task<bool> ExistsAsync(string relativePath, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("storage");

        public Task<string?> MoveAsync(string sourceRelativePath, string destinationFolder, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("storage");

        public string ToPublicPath(string? relativePath) => throw new InvalidOperationException("storage");

        public string ToRelativePath(string? path) => throw new InvalidOperationException("storage");
    }

    private sealed class UnusedCatalogApi : ICatalogProductDirectoryApi
    {
        public Task<IReadOnlyList<CatalogProductLookupItem>> LookupProductsAsync(IReadOnlyCollection<Guid> productIds,
            CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<CatalogProductLookupItem>>([]);
    }
}
