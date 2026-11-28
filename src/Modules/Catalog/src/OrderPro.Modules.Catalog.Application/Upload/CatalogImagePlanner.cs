using OrderPro.Modules.Catalog.Domain.Products.ProductImages;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Catalog.Application.Upload;

internal sealed record CatalogImagePlan(string? LogicalPath, string? TempSource);

internal static class CatalogImagePlanner
{
    public static string Normalize(string? imagePath) =>
        (imagePath ?? string.Empty).Trim().Replace('\\', '/').Trim('/');

    public static async Task<Result<CatalogImagePlan>> PlanAsync(
        IStorageProvider storage,
        string? imagePath,
        string destinationFolderKey,
        CancellationToken cancellationToken)
    {
        string trimmed = Normalize(imagePath);
        if (trimmed.Length == 0)
        {
            return new CatalogImagePlan(null, null);
        }

        string? tempFolder = storage.ResolveFolder(StorageFolderKeys.Temp);
        string? destinationFolder = storage.ResolveFolder(destinationFolderKey);
        if (tempFolder is null || destinationFolder is null)
        {
            return Result.Failure<CatalogImagePlan>(ProductImageErrors.InvalidImagePath);
        }

        string[] parts = trimmed.Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length < 2)
        {
            return Result.Failure<CatalogImagePlan>(ProductImageErrors.InvalidImagePath);
        }

        string? sourceFolder = storage.ResolveFolder(parts[0]);
        if (sourceFolder is not null
            && string.Equals(sourceFolder, tempFolder, StringComparison.OrdinalIgnoreCase))
        {
            if (!await storage.ExistsAsync(trimmed, cancellationToken))
            {
                return Result.Failure<CatalogImagePlan>(ProductImageErrors.ImageNotFound);
            }

            string fileName = Path.GetFileName(parts[^1]);
            if (string.IsNullOrWhiteSpace(fileName))
            {
                return Result.Failure<CatalogImagePlan>(ProductImageErrors.InvalidImagePath);
            }

            return new CatalogImagePlan($"{destinationFolder}/{fileName}", trimmed);
        }

        return new CatalogImagePlan(trimmed, null);
    }
}
