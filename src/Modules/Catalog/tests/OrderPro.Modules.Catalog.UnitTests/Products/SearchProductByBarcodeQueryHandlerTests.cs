using System.Data.Common;
using Microsoft.AspNetCore.Http;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Catalog.Application.Abstractions.Customers;
using OrderPro.Modules.Catalog.Application.Abstractions.Identity;
using OrderPro.Modules.Catalog.Application.Abstractions.Pricing;
using OrderPro.Modules.Catalog.Application.Products.Queries.SearchProductByBarcode;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using OrderPro.Modules.Catalog.Domain.Products;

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
        FakeAudience audience = AllowStore();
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
            new FakeAudience(Result.Failure<bool>(ProductErrors.CustomerNotFound(CustomerId))));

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
            new FakeAudience(Result.Success(false)));

        AssertProblem(result, 400, ProductErrors.StoreNotAllowed.Code);
        Assert.Equal(0, preview.Calls);
        Assert.NotEqual(Error.NullValue.Code, result.Error.Code);
    }

    private static FakeAudience AllowStore() => new(Result.Success(true));

    private static async Task<Result<ProductCardResponse>> Handle(
        RecordingPreview preview,
        string barcode,
        Guid customerId,
        Guid storeId,
        FakeAudience audience)
    {
        SearchProductByBarcodeQueryHandler handler = new(
            new ThrowingConnections(),
            new UnusedAccess(),
            preview,
            audience,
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
            DateTime.UtcNow);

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
        public ValueTask<DbConnection> OpenConnectionAsync() =>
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

    private sealed class FakeAudience(Result<bool> storeAllowed) : IAudienceCategoryLookupClient
    {
        public int StoreChecks { get; private set; }

        public Task<IReadOnlyDictionary<Guid, string>> GetCustomerNamesAsync(
            IReadOnlyCollection<Guid> ids,
            CancellationToken cancellationToken = default) =>
            EmptyNames();

        public Task<IReadOnlyDictionary<Guid, string>> GetCustomerCategoryNamesAsync(
            IReadOnlyCollection<Guid> ids,
            CancellationToken cancellationToken = default) =>
            EmptyNames();

        public Task<IReadOnlyDictionary<Guid, string>> GetStoreCategoryNamesAsync(
            IReadOnlyCollection<Guid> ids,
            CancellationToken cancellationToken = default) =>
            EmptyNames();

        public Task<Result<IReadOnlyList<Guid>>> GetAssignedCustomerCategoryIdsAsync(
            Guid customerId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success<IReadOnlyList<Guid>>([]));

        public Task<Result<IReadOnlyList<Guid>>> GetAssignedStoreCategoryIdsAsync(
            Guid storeId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success<IReadOnlyList<Guid>>([]));

        public Task<Result<bool>> IsActiveStoreForCustomerAsync(
            Guid customerId,
            Guid storeId,
            CancellationToken cancellationToken = default)
        {
            StoreChecks++;
            return Task.FromResult(storeAllowed);
        }

        public Task<Result<bool>> HasPositiveStockAsync(
            Guid storeId,
            Guid productId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success(false));

        public Task<Result<IReadOnlyDictionary<Guid, bool>>> GetPositiveStockMapAsync(
            Guid storeId,
            IReadOnlyList<Guid> productIds,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success<IReadOnlyDictionary<Guid, bool>>(new Dictionary<Guid, bool>()));

        public Task<Result<IReadOnlyDictionary<Guid, bool>>> GetPositiveStockMapAsync(
            Guid storeId,
            IReadOnlyList<BranchProductAvailabilityScope> branchProducts,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success<IReadOnlyDictionary<Guid, bool>>(new Dictionary<Guid, bool>()));

        private static Task<IReadOnlyDictionary<Guid, string>> EmptyNames() =>
            Task.FromResult<IReadOnlyDictionary<Guid, string>>(new Dictionary<Guid, string>());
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
