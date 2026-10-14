using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Pricing.Domain.Vendors;

namespace OrderPro.Modules.Pricing.Application.Vendors;

internal sealed record VendorImagePlan(string? LogicalPath, string? TempSource);

internal static class VendorImagePlanner
{
    public static string Normalize(IStorageProvider storage, string? imagePath) =>
        storage.ToRelativePath(imagePath);

    public static bool SamePath(IStorageProvider storage, string? left, string? right) =>
        string.Equals(Normalize(storage, left), Normalize(storage, right), StringComparison.OrdinalIgnoreCase);

    public static async Task<Result<VendorImagePlan>> PlanAsync(
        IStorageProvider storage,
        string? imagePath,
        CancellationToken cancellationToken)
    {
        string trimmed = Normalize(storage, imagePath);
        if (trimmed.Length == 0)
        {
            return new VendorImagePlan(null, null);
        }

        string? tempFolder = storage.ResolveFolder(StorageFolderKeys.Temp);
        string? vendorFolder = storage.ResolveFolder(StorageFolderKeys.Vendor);
        if (tempFolder is null || vendorFolder is null)
        {
            return Result.Failure<VendorImagePlan>(VendorErrors.InvalidImagePath);
        }

        string[] parts = trimmed.Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length < 2)
        {
            return Result.Failure<VendorImagePlan>(VendorErrors.InvalidImagePath);
        }

        string? sourceFolder = storage.ResolveFolder(parts[0]);
        if (sourceFolder is not null
            && string.Equals(sourceFolder, tempFolder, StringComparison.OrdinalIgnoreCase))
        {
            if (!await storage.ExistsAsync(trimmed, cancellationToken))
            {
                return Result.Failure<VendorImagePlan>(VendorErrors.ImageNotFound);
            }

            string fileName = Path.GetFileName(parts[^1]);
            if (string.IsNullOrWhiteSpace(fileName))
            {
                return Result.Failure<VendorImagePlan>(VendorErrors.InvalidImagePath);
            }

            return new VendorImagePlan($"{vendorFolder}/{fileName}", trimmed);
        }

        return new VendorImagePlan(trimmed, null);
    }
}
