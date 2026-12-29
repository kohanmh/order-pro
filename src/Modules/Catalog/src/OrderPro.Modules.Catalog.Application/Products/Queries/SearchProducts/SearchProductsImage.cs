using OrderPro.BuildingBlocks.Application.Storage;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.SearchProducts;

internal static class SearchProductsImage
{
    internal static string? ToPublicPath(IStorageProvider storage, string? imagePath) =>
        string.IsNullOrWhiteSpace(imagePath) ? null : storage.ToPublicPath(imagePath);
}
