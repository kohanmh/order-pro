using OrderPro.Modules.Engagement.Domain.Banners;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Engagement.Application.Banners;

internal sealed record BannerImagePlan(string? LogicalPath, string? TempSource);

internal static class BannerImagePlanner
{
    public static string Normalize(IStorageProvider storage, string? imagePath) =>
        storage.ToRelativePath(imagePath);

    public static bool SamePath(IStorageProvider storage, string? left, string? right) =>
        string.Equals(Normalize(storage, left), Normalize(storage, right), StringComparison.OrdinalIgnoreCase);

    public static async Task<Result<BannerImagePlan>> PlanAsync(
        IStorageProvider storage,
        string? imagePath,
        CancellationToken cancellationToken)
    {
        string trimmed = Normalize(storage, imagePath);
        if (trimmed.Length == 0)
        {
            return new BannerImagePlan(null, null);
        }

        string? tempFolder = storage.ResolveFolder(StorageFolderKeys.Temp);
        string? bannerFolder = storage.ResolveFolder(StorageFolderKeys.Banner);
        if (tempFolder is null || bannerFolder is null)
        {
            return Result.Failure<BannerImagePlan>(BannerErrors.InvalidImagePath);
        }

        string[] parts = trimmed.Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length < 2)
        {
            return Result.Failure<BannerImagePlan>(BannerErrors.InvalidImagePath);
        }

        string? sourceFolder = storage.ResolveFolder(parts[0]);
        if (sourceFolder is not null
            && string.Equals(sourceFolder, tempFolder, StringComparison.OrdinalIgnoreCase))
        {
            if (!await storage.ExistsAsync(trimmed, cancellationToken))
            {
                return Result.Failure<BannerImagePlan>(BannerErrors.ImageNotFound);
            }

            string fileName = Path.GetFileName(parts[^1]);
            if (string.IsNullOrWhiteSpace(fileName))
            {
                return Result.Failure<BannerImagePlan>(BannerErrors.InvalidImagePath);
            }

            return new BannerImagePlan($"{bannerFolder}/{fileName}", trimmed);
        }

        return new BannerImagePlan(trimmed, null);
    }
}
