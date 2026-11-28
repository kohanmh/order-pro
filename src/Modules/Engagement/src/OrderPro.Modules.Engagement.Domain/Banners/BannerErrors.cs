
namespace OrderPro.Modules.Engagement.Domain.Banners;

public static class BannerErrors
{
    public static Error NotFound(Guid bannerId) =>
        Error.NotFound("Banners.NotFound", $"The banner with the identifier {bannerId} was not found");

    public static readonly Error InvalidBanner =
        Error.Problem("Banners.InvalidBanner", "Banner is invalid");

    public static readonly Error ConcurrencyConflict =
        Error.Conflict("Banners.ConcurrencyConflict", "Banner changed since it was loaded");

    public static readonly Error AudienceConflict =
        Error.Conflict("Banners.AudienceConflict", "Banner audience could not be updated");

    public static readonly Error InvalidImagePath =
        Error.Problem("Banners.InvalidImagePath", "The image path is invalid");

    public static readonly Error ImageNotFound =
        Error.NotFound("Banners.ImageNotFound", "The uploaded image was not found");
}
