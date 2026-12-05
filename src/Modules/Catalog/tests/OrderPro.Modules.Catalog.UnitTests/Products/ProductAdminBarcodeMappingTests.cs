using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetAdminProducts;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

namespace OrderPro.Modules.Catalog.UnitTests.Products;

public sealed class ProductAdminBarcodeMappingTests
{
    [Fact]
    public async Task Composer_keeps_leading_zero_barcode_as_string()
    {
        ProductAdminRow row = Row(barcode: "0123456789012");

        ProductAdminResponse item = Assert.Single(await ProductAdminComposer.ComposeAsync([row], new FakeStorage()));

        Assert.Equal("0123456789012", item.Barcode);
        Assert.StartsWith("0", item.Barcode, StringComparison.Ordinal);
        Assert.IsType<string>(item.Barcode);
    }

    [Fact]
    public async Task Composer_maps_empty_barcode_without_coercing_to_number()
    {
        ProductAdminRow row = Row(barcode: string.Empty);

        ProductAdminResponse item = Assert.Single(await ProductAdminComposer.ComposeAsync([row], new FakeStorage()));

        Assert.Equal(string.Empty, item.Barcode);
        Assert.Equal(typeof(string), item.Barcode.GetType());
    }

    [Fact]
    public void Product_admin_barcode_dto_property_is_string()
    {
        Assert.Equal(typeof(string), typeof(ProductAdminResponse).GetProperty(nameof(ProductAdminResponse.Barcode))!.PropertyType);
        Assert.Equal(typeof(string), typeof(ProductAdminRow).GetProperty(nameof(ProductAdminRow.Barcode))!.PropertyType);
    }

    private static ProductAdminRow Row(string barcode) =>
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
            null);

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
