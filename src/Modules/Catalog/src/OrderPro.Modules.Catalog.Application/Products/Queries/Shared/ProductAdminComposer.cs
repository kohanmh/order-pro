using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetAdminProducts;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

internal sealed record ProductAdminRow(
    Guid Id,
    string Name,
    string Sku,
    string Barcode,
    Guid? BrandId,
    string? BrandName,
    Guid? TaxRateId,
    string? TaxRateName,
    decimal? TaxRatePercent,
    string Unit,
    int PackSize,
    int PiecesPerCarton,
    decimal BasePrice,
    bool IsActive,
    bool IsFeatured,
    byte[] RowVersion,
    string? ImagePath);

internal static class ProductAdminComposer
{
    public static async Task<List<ProductAdminResponse>> ComposeAsync(
        IReadOnlyList<ProductAdminRow> rows,
        IStorageProvider storage)
    {
        if (rows.Count == 0)
        {
            return [];
        }

        return rows.Select(row => new ProductAdminResponse(
            row.Id,
            row.Name,
            row.Sku,
            row.Barcode,
            ProductUnitDisplay.ToFa(row.Unit),
            row.PackSize,
            row.BasePrice,
            row.IsActive,
            row.IsFeatured,
            Convert.ToBase64String(row.RowVersion),
            string.IsNullOrWhiteSpace(row.ImagePath) ? null : storage.ToPublicPath(row.ImagePath),
            row.BrandId is Guid brandId
                ? new ProductAdminBrandResponse(brandId, row.BrandName ?? string.Empty)
                : null,
            row.TaxRateId is Guid taxRateId
                ? new ProductAdminTaxRateResponse(
                    taxRateId,
                    row.TaxRateName ?? string.Empty,
                    row.TaxRatePercent ?? 0)
                : null)).ToList();
    }
}
