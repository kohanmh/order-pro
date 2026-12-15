using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Engagement.Application.Discounts;

internal sealed record DiscountImagePlan(string? LogicalPath, string? TempSource);

internal static class DiscountImagePlanner
{
    public static string Normalize(IStorageProvider storage, string? imagePath) =>
        storage.ToRelativePath(imagePath);

    public static bool SamePath(IStorageProvider storage, string? left, string? right) =>
        string.Equals(Normalize(storage, left), Normalize(storage, right), StringComparison.OrdinalIgnoreCase);

    public static async Task<Result<DiscountImagePlan>> PlanAsync(
        IStorageProvider storage,
        string? imagePath,
        CancellationToken cancellationToken)
    {
        string trimmed = Normalize(storage, imagePath);
        if (trimmed.Length == 0)
        {
            return new DiscountImagePlan(null, null);
        }

        string? tempFolder = storage.ResolveFolder(StorageFolderKeys.Temp);
        string? discountFolder = storage.ResolveFolder(StorageFolderKeys.Discount);
        if (tempFolder is null || discountFolder is null)
        {
            return Result.Failure<DiscountImagePlan>(DiscountErrors.InvalidImagePath);
        }

        string[] parts = trimmed.Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length < 2)
        {
            return Result.Failure<DiscountImagePlan>(DiscountErrors.InvalidImagePath);
        }

        string? sourceFolder = storage.ResolveFolder(parts[0]);
        if (sourceFolder is not null
            && string.Equals(sourceFolder, tempFolder, StringComparison.OrdinalIgnoreCase))
        {
            if (!await storage.ExistsAsync(trimmed, cancellationToken))
            {
                return Result.Failure<DiscountImagePlan>(DiscountErrors.ImageNotFound);
            }

            string fileName = Path.GetFileName(parts[^1]);
            if (string.IsNullOrWhiteSpace(fileName))
            {
                return Result.Failure<DiscountImagePlan>(DiscountErrors.InvalidImagePath);
            }

            return new DiscountImagePlan($"{discountFolder}/{fileName}", trimmed);
        }

        return new DiscountImagePlan(trimmed, null);
    }

    public static string? ToPublicOrNull(IStorageProvider storage, string? imagePath)
    {
        string relative = Normalize(storage, imagePath);
        if (relative.Length == 0)
        {
            return null;
        }

        string publicPath = storage.ToPublicPath(relative);
        return string.IsNullOrWhiteSpace(publicPath) ? null : publicPath;
    }
}
