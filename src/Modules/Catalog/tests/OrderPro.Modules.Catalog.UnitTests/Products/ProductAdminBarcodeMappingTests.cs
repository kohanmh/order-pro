using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetAdminProducts;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Catalog.UnitTests.Products;

public sealed class ProductAdminBarcodeMappingTests
{
    [Fact]
    public async Task Composer_keeps_leading_zero_barcode_as_string()
    {
        ProductAdminRow row = Row(barcode: "0123456789012");

        ProductAdminResponse item = Assert.Single(await ProductAdminComposer.ComposeAsync([row], new FakeStorage(), new FakePricing(), TestContext.Current.CancellationToken));

        Assert.Equal("0123456789012", item.Barcode);
        Assert.StartsWith("0", item.Barcode, StringComparison.Ordinal);
        Assert.IsType<string>(item.Barcode);
    }

    [Fact]
    public async Task Composer_maps_empty_barcode_without_coercing_to_number()
    {
        ProductAdminRow row = Row(barcode: string.Empty);

        ProductAdminResponse item = Assert.Single(await ProductAdminComposer.ComposeAsync([row], new FakeStorage(), new FakePricing(), TestContext.Current.CancellationToken));

        Assert.Equal(string.Empty, item.Barcode);
        Assert.Equal(typeof(string), item.Barcode.GetType());
    }

    [Fact]
    public void Product_admin_barcode_dto_property_is_string()
    {
        Assert.Equal(typeof(string), typeof(ProductAdminResponse).GetProperty(nameof(ProductAdminResponse.Barcode))!.PropertyType);
        Assert.Equal(typeof(string), typeof(ProductAdminRow).GetProperty(nameof(ProductAdminRow.Barcode))!.PropertyType);
    }

    [Fact]
    public async Task Composer_lists_the_owner_first_and_batches_the_vendor_lookups_for_the_page()
    {
        var owner = Guid.NewGuid();
        var other = Guid.NewGuid();
        ProductAdminRow shared = Row(barcode: "1", vendorId: owner);
        ProductAdminRow owned = Row(barcode: "2", vendorId: owner);
        ProductAdminRow none = Row(barcode: "3");
        var pricing = new FakePricing
        {
            Offers = [new(shared.Id, other), new(shared.Id, owner)],
            Names = { [owner] = "Zagros", [other] = "Alborz" }
        };

        List<ProductAdminResponse> items =
            await ProductAdminComposer.ComposeAsync([shared, owned, none], new FakeStorage(), pricing, TestContext.Current.CancellationToken);

        Assert.Equal(3, items.Count);
        Assert.Equal(["Zagros", "Alborz"], items[0].Vendors.Select(vendor => vendor.Name));
        Assert.Equal([owner], items[1].Vendors.Select(vendor => vendor.Id));
        Assert.Empty(items[2].Vendors);
        Assert.Equal(2, pricing.Calls);
    }

    private static ProductAdminRow Row(string barcode, Guid? vendorId = null) =>
        new(
            Guid.NewGuid(),
            "Sample",
            "SKU-1",
            barcode,
            null,
            null,
            null,
            null,
            null,
            "Piece",
            1,
            12,
            1000m,
            true,
            false,
            [1, 2, 3, 4],
            null,
            vendorId);

    private sealed class FakePricing : IPricingApi
    {
        public IReadOnlyList<PricingProductVendorOwner> Offers { get; init; } = [];
        public Dictionary<Guid, string> Names { get; } = [];
        public int Calls { get; private set; }

        public Task<IReadOnlyList<PricingProductVendorOwner>> GetActiveVendorOwnersAsync(IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken = default)
        {
            Calls++;
            return Task.FromResult(Offers);
        }

        public Task<IReadOnlyList<PricingVendorProfile>> LookupVendorProfilesAsync(IReadOnlyCollection<Guid> vendorIds, CancellationToken cancellationToken = default)
        {
            Calls++;
            return Task.FromResult<IReadOnlyList<PricingVendorProfile>>([.. vendorIds.Select(id => new PricingVendorProfile(id, Names[id], null))]);
        }

        public Task<IReadOnlyList<Guid>> GetActiveProductIdsForVendorAsync(Guid vendorId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<PricingVendorListPrice>> GetVendorListPricesAsync(IReadOnlyList<PricingVendorListPriceItem> items, Guid? vendorId = null, Guid? customerId = null, Guid? storeId = null, Guid userId = default, bool isVisitorSession = false, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<PricingVendorListPrice>> GetVendorListPricesAsync(IReadOnlyList<PricingVendorListPriceItem> items, Guid? vendorId, Guid? customerId, Guid? storeId, IReadOnlyCollection<Guid> allowedVendorBranchIds, Guid userId = default, bool isVisitorSession = false, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<PricingActiveBranchProduct>> GetActiveVendorOffersAsync(Guid vendorId, IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<ImportPricingVendorProductsResponse> ImportVendorProductsAsync(ImportPricingVendorProductsRequest request, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<ImportPricingVendorPricesResponse> ImportVendorPricesAsync(ImportPricingVendorPricesRequest request, CancellationToken cancellationToken = default) => throw new NotSupportedException();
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
