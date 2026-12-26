using OrderPro.Modules.Catalog.Domain.Products;
using System.Data.Common;
using Microsoft.AspNetCore.Http;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Catalog.Application.Abstractions.Identity;
using OrderPro.Modules.Catalog.Application.Abstractions.Pricing;
using OrderPro.Modules.Catalog.Application.Products.Queries.SearchProductByBarcode;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using OrderPro.Modules.Catalog.Domain.ProductStockAlerts;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Inventory.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Catalog.UnitTests.Products;

public sealed class SearchProductByBarcodeQueryHandlerTests
{
    private static readonly Guid CustomerId = Guid.Parse("4ca3af39-a1fb-4902-b7f4-6ecfc2ccc769");
    private static readonly Guid StoreId = Guid.Parse("be59bda7-c8f1-440f-bad0-c7467a149e5a");
    private static readonly Guid UserId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private const string Barcode = "QA20261110043426";

    [Fact]
    public async Task Valid_barcode_with_context_reads_the_catalog_before_pricing()
    {
        RecordingPreview preview = new();
        InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Handle(preview, Barcode, CustomerId, StoreId, AllowStore()));

        Assert.Equal("catalog-read", error.Message);
        Assert.Equal(0, preview.Calls);
    }

    [Fact]
    public async Task Valid_barcode_without_context_is_400_and_does_not_price()
    {
        RecordingPreview preview = new();
        FakeCustomerApi audience = AllowStore();
        Result<ProductCardResponse> result = await Handle(preview, Barcode, Guid.Empty, Guid.Empty, audience);

        AssertProblem(result, 400, ProductErrors.ContextRequired.Code);
        Assert.Equal(0, preview.Calls);
        Assert.Equal(0, audience.StoreChecks);
        Assert.NotEqual(StatusCodes.Status500InternalServerError, StatusOf(result));
    }

    [Fact]
    public async Task Missing_store_is_400_and_does_not_price()
    {
        RecordingPreview preview = new();
        Result<ProductCardResponse> result = await Handle(preview, Barcode, CustomerId, Guid.Empty, AllowStore());

        AssertProblem(result, 400, ProductErrors.ContextRequired.Code);
        Assert.Equal(0, preview.Calls);
    }

    [Fact]
    public void Unknown_barcode_is_404()
    {
        Result<ProductCardRow> result = SearchProductByBarcodeQueryHandler.SelectActive([]);

        Assert.Equal(ProductErrors.BarcodeNotFound.Code, result.Error.Code);
        Assert.Equal(StatusCodes.Status404NotFound, StatusOf(Result.Failure<ProductCardResponse>(result.Error)));
    }

    [Fact]
    public void Inactive_product_is_404_and_not_an_internal_error()
    {
        Result<ProductCardRow> result = SearchProductByBarcodeQueryHandler.SelectActive([Row(false)]);

        Assert.Equal(ProductErrors.Inactive.Code, result.Error.Code);
        Assert.Equal(StatusCodes.Status404NotFound, StatusOf(Result.Failure<ProductCardResponse>(result.Error)));
        Assert.NotEqual(Error.NullValue.Code, result.Error.Code);
    }

    [Fact]
    public void Active_match_is_kept_when_an_inactive_row_shares_the_barcode()
    {
        var activeId = Guid.Parse("9bd99883-a077-43e6-8e59-97c9f04a3854");
        Result<ProductCardRow> result = SearchProductByBarcodeQueryHandler.SelectActive(
            [Row(false), Row(true, activeId)]);

        Assert.True(result.IsSuccess);
        Assert.Equal(activeId, result.Value.Id);
    }

    [Fact]
    public async Task Unknown_customer_is_404_and_does_not_price()
    {
        RecordingPreview preview = new();
        Result<ProductCardResponse> result = await Handle(
            preview,
            Barcode,
            CustomerId,
            StoreId,
            new FakeCustomerApi(CustomerStorefrontAudienceStatus.CustomerNotFound));

        AssertProblem(result, 404, ProductErrors.CustomerNotFound(CustomerId).Code);
        Assert.Equal(0, preview.Calls);
    }

    [Fact]
    public async Task Store_outside_customer_is_400_and_does_not_price()
    {
        RecordingPreview preview = new();
        Result<ProductCardResponse> result = await Handle(
            preview,
            Barcode,
            CustomerId,
            StoreId,
            new FakeCustomerApi(CustomerStorefrontAudienceStatus.StoreNotAllowed));

        AssertProblem(result, 400, ProductErrors.StoreNotAllowed.Code);
        Assert.Equal(0, preview.Calls);
        Assert.NotEqual(Error.NullValue.Code, result.Error.Code);
    }

    private static FakeCustomerApi AllowStore() => new();

    private static async Task<Result<ProductCardResponse>> Handle(
        RecordingPreview preview,
        string barcode,
        Guid customerId,
        Guid storeId,
        FakeCustomerApi customerApi)
    {
        SearchProductByBarcodeQueryHandler handler = new(
            new ThrowingConnections(),
            new UnusedAccess(),
            new StorefrontProductPricing(customerApi, new FakePricingApi(), preview),
            customerApi,
            new UnusedInventory(),
            new UnusedStockAlerts(),
            new UnusedStorage());
        return await handler.Handle(
            new SearchProductByBarcodeQuery(barcode, customerId, storeId, UserId),
            CancellationToken.None);
    }

    private static ProductCardRow Row(bool active, Guid? id = null) =>
        new(
            id ?? Guid.Parse("9bd99883-a077-43e6-8e59-97c9f04a3854"),
            "QA",
            "qa",
            "SKU",
            Barcode,
            null,
            null,
            string.Empty,
            "piece",
            1,
            10,
            1,
            1,
            1000m,
            active,
            false,
            0,
            DateTime.UtcNow,
            null);

    private static void AssertProblem(Result<ProductCardResponse> result, int status, string code)
    {
        Assert.True(result.IsFailure);
        Assert.Equal(code, result.Error.Code);
        Assert.Equal(status, StatusOf(result));
    }

    private static int? StatusOf(Result<ProductCardResponse> result)
    {
        IResult http = ApiResults.Problem(result);
        return (http as IStatusCodeHttpResult)?.StatusCode;
    }

    private sealed class ThrowingConnections : IDbConnectionFactory
    {
        public ValueTask<DbConnection> OpenConnectionAsync(CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("catalog-read");
    }

    private sealed class RecordingPreview : IProductPricePreview
    {
        public int Calls { get; private set; }

        public Task<Result<IReadOnlyList<CatalogPricePreviewResult>>> PreviewManyAsync(
            IReadOnlyList<CatalogPricePreviewItem> items,
            Guid? customerId,
            IReadOnlyList<Guid> customerCategoryIds,
            IReadOnlyList<Guid> storeCategoryIds,
            Guid? vendorId,
            CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(Result.Success<IReadOnlyList<CatalogPricePreviewResult>>([]));
        }
    }

    private sealed class UnusedAccess : IUserProductAccess
    {
        public Task<Result<ProductCategoryGrant>> GetAsync(Guid userId, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("access");
    }

    private sealed class UnusedInventory : IInventoryApi
    {
        public Task<IReadOnlyDictionary<Guid, bool>> GetPositiveStockMapAsync(
            Guid storeId,
            IReadOnlyList<InventoryBranchProductScope> branchProducts,
            CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("inventory");
    }

    private sealed class UnusedStockAlerts : IProductStockAlertRepository
    {
        public Task<bool> ExistsPendingAsync(Guid userId, Guid customerId, Guid storeId, Guid vendorProductId,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<IReadOnlySet<Guid>> GetPendingVendorProductIdsAsync(Guid userId, Guid customerId, Guid storeId,
            IReadOnlyCollection<Guid> vendorProductIds, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("stock-alerts");

        public void Insert(ProductStockAlert alert) => throw new NotSupportedException();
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

        public int StoreChecks { get; private set; }

        public Task<IReadOnlyList<Guid>> GetStoreVendorBranchIdsAsync(
            Guid storeId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Guid>>([]);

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
            StoreChecks++;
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

    private sealed class FakePricingApi : IPricingApi
    {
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
            CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("vendor-list-prices");

        public Task<IReadOnlyList<PricingVendorListPrice>> GetVendorListPricesAsync(
            IReadOnlyList<PricingVendorListPriceItem> items,
            Guid? vendorId,
            Guid? customerId,
            Guid? storeId,
            IReadOnlyCollection<Guid> allowedVendorBranchIds,
            Guid userId = default,
            bool isVisitorSession = false,
            CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("vendor-list-prices");

        public Task<IReadOnlyList<Guid>> GetActiveProductIdsForBranchesAsync(
            IReadOnlyCollection<Guid> vendorBranchIds,
            IReadOnlyCollection<Guid> productIds,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Guid>>([]);

        public Task<IReadOnlyList<Guid>> GetActiveProductIdsForVendorAsync(
            Guid vendorId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Guid>>([]);

        public Task<IReadOnlyList<PricingActiveBranchProduct>> GetActiveVendorOffersAsync(
            Guid vendorId,
            IReadOnlyCollection<Guid> productIds,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<PricingBranchProductIdsLookup> GetActiveProductIdsForBranchAsync(
            Guid vendorBranchId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new PricingBranchProductIdsLookup(true, []));

        public Task<IReadOnlyList<PricingActiveBranchProduct>> GetActiveBranchProductsAsync(
            IReadOnlyCollection<Guid> vendorBranchIds,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<PricingActiveBranchProduct>>([]);

        public Task<IReadOnlyList<PricingActiveBranchProduct>> GetActiveBranchProductsAsync(
            IReadOnlyCollection<Guid> vendorBranchIds,
            IReadOnlyCollection<Guid> productIds,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<PricingActiveBranchProduct>>([]);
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
}
