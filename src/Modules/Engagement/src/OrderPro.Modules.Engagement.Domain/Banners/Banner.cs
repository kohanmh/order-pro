using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Engagement.Domain.Banners;

public static class BannerErrors
{
    public static Error NotFound(Guid bannerId) =>
        Error.NotFound("Banners.NotFound", $"The banner with the identifier {bannerId} was not found");

    public static readonly Error InvalidBanner =
        Error.Problem("Banners.InvalidBanner", "Banner is invalid");

    public static readonly Error ConcurrencyConflict =
        Error.Conflict("Banners.ConcurrencyConflict", "Banner changed since it was loaded");

    public static readonly Error InvalidImagePath =
        Error.Problem("Banners.InvalidImagePath", "The image path is invalid");

    public static readonly Error ImageNotFound =
        Error.NotFound("Banners.ImageNotFound", "The uploaded image was not found");
}

public sealed class Banner : Entity
{
    private Banner()
    {
    }

    public Guid Id { get; private set; }
    public string Title { get; private set; } = null!;
    public string MediaObjectKey { get; private set; } = null!;
    public string TargetPath { get; private set; } = null!;
    public int SortOrder { get; private set; }
    public bool IsActive { get; private set; } = true;
    public DateTime? StartsAtUtc { get; private set; }
    public DateTime? EndsAtUtc { get; private set; }
    public string AudienceJson { get; private set; } = "{}";
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public static Result<Banner> Create(
        string title,
        string objectKey,
        string targetPath,
        int sort,
        DateTime? start,
        DateTime? end,
        DateTime now,
        string? audienceJson = null)
    {
        if (string.IsNullOrWhiteSpace(objectKey) || end.HasValue && start.HasValue && end <= start)
        {
            return Result.Failure<Banner>(BannerErrors.InvalidBanner);
        }

        return new Banner
        {
            Id = Guid.NewGuid(),
            Title = (title ?? string.Empty).Trim(),
            MediaObjectKey = objectKey.Trim(),
            TargetPath = (targetPath ?? string.Empty).Trim(),
            SortOrder = sort,
            StartsAtUtc = start,
            EndsAtUtc = end,
            AudienceJson = NormalizeAudience(audienceJson),
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };
    }

    public bool IsVisible(DateTime now) =>
        IsActive
        && (!StartsAtUtc.HasValue || StartsAtUtc <= now)
        && (!EndsAtUtc.HasValue || EndsAtUtc >= now);

    public Result Configure(
        string title,
        string objectKey,
        string targetPath,
        int sort,
        DateTime? start,
        DateTime? end,
        bool isActive,
        DateTime now,
        string? audienceJson = null)
    {
        if (string.IsNullOrWhiteSpace(objectKey) || end.HasValue && start.HasValue && end <= start)
        {
            return Result.Failure(BannerErrors.InvalidBanner);
        }

        Title = (title ?? string.Empty).Trim();
        MediaObjectKey = objectKey.Trim();
        TargetPath = (targetPath ?? string.Empty).Trim();
        SortOrder = sort;
        StartsAtUtc = start;
        EndsAtUtc = end;
        IsActive = isActive;
        AudienceJson = NormalizeAudience(audienceJson);
        UpdatedAtUtc = now;
        return Result.Success();
    }

    public void Archive() => IsActive = false;

    private static string NormalizeAudience(string? audienceJson)
    {
        string value = string.IsNullOrWhiteSpace(audienceJson) ? "{}" : audienceJson.Trim();
        return value.Length > 8000 ? "{}" : value;
    }
}
