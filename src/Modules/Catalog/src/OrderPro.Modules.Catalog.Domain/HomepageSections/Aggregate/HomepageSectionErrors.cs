namespace OrderPro.Modules.Catalog.Domain.HomepageSections;

public static class HomepageSectionErrors
{
    public static Error NotFound(Guid sectionId) =>
        Error.NotFound("HomepageSections.NotFound", $"بخش صفحه اصلی با شناسه {sectionId} یافت نشد.");

    public static readonly Error InvalidMaxProducts =
        Error.Problem("HomepageSections.InvalidMaxProducts", "حداکثر تعداد محصولات باید حداقل 1 باشد.");

    public static readonly Error ReversedSchedule =
        Error.Problem("HomepageSections.ReversedSchedule", "زمان پایان بخش صفحه اصلی نمی تواند قبل از زمان شروع آن باشد.");

    public static readonly Error ConcurrencyConflict =
        Error.Conflict("HomepageSections.ConcurrencyConflict", "بخش صفحه اصلی از زمان بارگذاری تغییر کرده است. لطفا صفحه را به روزرسانی کنید.");

    public static readonly Error InvalidRowVersion =
        Error.Problem("HomepageSections.InvalidRowVersion", "نسخه داده ارسال شده نامعتبر است.");

    public static readonly Error InvalidDisplayType =
        Error.Problem("HomepageSections.InvalidDisplayType", "نوع نمایش بخش صفحه اصلی نامعتبر است.");

    public static readonly Error AudienceUnavailable =
        Error.Problem("Homepage.AudienceUnavailable", "مخاطب هدف صفحه اصلی قابل شناسایی نیست.");

    public static readonly Error StoreUnavailable =
        Error.Problem("Homepage.StoreUnavailable", "فروشگاه مربوط به صفحه اصلی قابل شناسایی نیست.");

    public static readonly Error StockUnavailable =
        Error.Problem("Homepage.StockUnavailable", "موجودی انبار مربوط به صفحه اصلی قابل شناسایی نیست.");
}
