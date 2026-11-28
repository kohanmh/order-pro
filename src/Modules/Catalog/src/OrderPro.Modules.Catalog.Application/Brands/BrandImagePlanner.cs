using OrderPro.Modules.Catalog.Domain.Brands;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Catalog.Application.Brands;

internal sealed record BrandImagePlan(string? LogicalPath, string? TempSource);

internal static class BrandImagePlanner
{
    public static string Normalize(string? imagePath) =>
        (imagePath ?? string.Empty).Trim().Replace('\\', '/').Trim('/');

    public static bool SamePath(string? left, string? right) =>
        string.Equals(Normalize(left), Normalize(right), StringComparison.OrdinalIgnoreCase);

    public static async Task<Result<BrandImagePlan>> PlanAsync(
        IStorageProvider storage,
        string? imagePath,
        CancellationToken cancellationToken)
    {
        string trimmed = Normalize(imagePath);
        if (trimmed.Length == 0)
        {
            return new BrandImagePlan(null, null);
        }

        string? tempFolder = storage.ResolveFolder(StorageFolderKeys.Temp);
        string? brandFolder = storage.ResolveFolder(StorageFolderKeys.Brand);
        if (tempFolder is null || brandFolder is null)
        {
            return Result.Failure<BrandImagePlan>(BrandErrors.InvalidImagePath);
        }

        string[] parts = trimmed.Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length < 2)
        {
            return Result.Failure<BrandImagePlan>(BrandErrors.InvalidImagePath);
        }

        string? sourceFolder = storage.ResolveFolder(parts[0]);
        if (sourceFolder is not null
            && string.Equals(sourceFolder, tempFolder, StringComparison.OrdinalIgnoreCase))
        {
            if (!await storage.ExistsAsync(trimmed, cancellationToken))
            {
                return Result.Failure<BrandImagePlan>(BrandErrors.ImageNotFound);
            }

            string fileName = Path.GetFileName(parts[^1]);
            if (string.IsNullOrWhiteSpace(fileName))
            {
                return Result.Failure<BrandImagePlan>(BrandErrors.InvalidImagePath);
            }

            return new BrandImagePlan($"{brandFolder}/{fileName}", trimmed);
        }

        return new BrandImagePlan(trimmed, null);
    }
}
