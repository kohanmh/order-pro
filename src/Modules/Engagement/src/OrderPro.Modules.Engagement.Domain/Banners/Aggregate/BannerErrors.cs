namespace OrderPro.Modules.Engagement.Domain.Banners;

public static class BannerErrors
{
    public static Error NotFound(Guid bannerId) =>
        Error.NotFound("Banners.NotFound", $"بنر با شناسه {bannerId} یافت نشد.");

    public static readonly Error InvalidBanner =
        Error.Problem("Banners.InvalidBanner", "بنر نامعتبر است.");

    public static readonly Error ConcurrencyConflict =
        Error.Conflict("Banners.ConcurrencyConflict", "بنر از زمان بارگذاری تغییر کرده است. لطفا صفحه را به روزرسانی کنید.");

    public static readonly Error AudienceConflict =
        Error.Conflict("Banners.AudienceConflict", "مخاطبان بنر قابل به روزرسانی نیستند.");

    public static readonly Error InvalidImagePath =
        Error.Problem("Banners.InvalidImagePath", "مسیر تصویر نامعتبر است.");

    public static readonly Error ImageNotFound =
        Error.NotFound("Banners.ImageNotFound", "تصویر بارگذاری شده یافت نشد.");
}