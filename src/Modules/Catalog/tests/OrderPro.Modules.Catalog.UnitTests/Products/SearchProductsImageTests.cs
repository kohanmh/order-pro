using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Catalog.Infrastructure.Products;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.Modules.Catalog.Application.Products.Queries.SearchProducts;

namespace OrderPro.Modules.Catalog.UnitTests.Products;

public sealed class SearchProductsImageTests
{
    [Fact]
    public void Product_with_image_keeps_the_public_primary_path()
    {
        string? path = SearchProductsImage.ToPublicPath(
            new FakeStorage(),
            "products/primary.png");

        Assert.Equal("/files/products/primary.png", path);
    }

    [Fact]
    public void Product_without_image_returns_null()
    {
        Assert.Null(SearchProductsImage.ToPublicPath(new FakeStorage(), null));
        Assert.Null(SearchProductsImage.ToPublicPath(new FakeStorage(), "  "));
    }

    [Fact]
    public void Primary_image_sql_picks_one_non_archived_row_per_product()
    {
        string sql = ProductLookupSql.PrimaryImageApplySql;

        Assert.Contains("OUTER APPLY", sql, StringComparison.Ordinal);
        Assert.Contains("TOP (1)", sql, StringComparison.Ordinal);
        Assert.Contains("[catalog].ProductImages", sql, StringComparison.Ordinal);
        Assert.Contains("i.IsArchived = 0", sql, StringComparison.Ordinal);
        Assert.Contains(
            "ORDER BY i.IsPrimary DESC, i.SortOrder ASC, i.Id ASC",
            sql,
            StringComparison.Ordinal);
        Assert.DoesNotContain("SELECT *", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void Lookup_sql_loads_the_primary_image_for_the_requested_ids()
    {
        string sql = ProductLookupSql.LookupSql;

        Assert.Contains("img.[ImagePath] AS ImagePath", sql, StringComparison.Ordinal);
        Assert.Contains(ProductLookupSql.PrimaryImageApplySql, sql, StringComparison.Ordinal);
        Assert.Contains("p.[Id] IN @Ids", sql, StringComparison.Ordinal);
        Assert.Contains("p.[Name]", sql, StringComparison.Ordinal);
        Assert.Contains("p.[Sku]", sql, StringComparison.Ordinal);
        Assert.Contains("p.[Barcode]", sql, StringComparison.Ordinal);
        Assert.DoesNotContain("SELECT *", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void Search_and_lookup_sql_pass_catalog_read_only_schema_validation()
    {
        ReadOnlySqlValidator.Validate(ProductLookupSql.SearchSql, "catalog");
        ReadOnlySqlValidator.Validate(ProductLookupSql.LookupSql, "catalog");
        Assert.DoesNotContain("COUNT(", ProductLookupSql.SearchSql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("COUNT(", ProductLookupSql.LookupSql, StringComparison.OrdinalIgnoreCase);
    }

    internal sealed class FakeStorage : IStorageProvider
    {
        public string ToPublicPath(string? relativePath) =>
            string.IsNullOrWhiteSpace(relativePath) ? string.Empty : $"/files/{relativePath}";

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
