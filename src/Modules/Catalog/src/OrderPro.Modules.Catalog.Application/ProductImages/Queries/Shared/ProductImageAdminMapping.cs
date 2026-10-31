using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.Modules.Catalog.Application.ProductImages.Queries.GetAdminProductImages;

namespace OrderPro.Modules.Catalog.Application.ProductImages.Queries.Shared;

internal sealed record ProductImageAdminRow(
    Guid Id,
    Guid ProductId,
    string ImagePath,
    string AltText,
    bool IsPrimary,
    int SortOrder,
    byte[] RowVersion,
    string ProductName,
    string ProductSku);

internal static class ProductImageAdminMapping
{
    public static ProductImageAdminResponse Map(ProductImageAdminRow row, IStorageProvider storage) =>
        new(
            row.Id,
            row.ProductId,
            storage.ToPublicPath(row.ImagePath),
            row.AltText ?? string.Empty,
            row.IsPrimary,
            row.SortOrder,
            Convert.ToBase64String(row.RowVersion),
            row.ProductName ?? string.Empty,
            row.ProductSku ?? string.Empty);
}
