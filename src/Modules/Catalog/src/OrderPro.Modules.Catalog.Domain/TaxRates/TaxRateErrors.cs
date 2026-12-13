namespace OrderPro.Modules.Catalog.Domain.TaxRates;

public static class TaxRateErrors
{
    public static Error NotFound(Guid taxRateId) =>
        Error.NotFound("TaxRates.NotFound", $"نرخ مالیات با شناسه {taxRateId} یافت نشد.");

    public static readonly Error InvalidPercent =
        Error.Problem("TaxRates.InvalidPercent", "درصد مالیات باید بین 0 تا 100 باشد.");

    public static readonly Error NameAlreadyExists =
        Error.Conflict("TaxRates.NameAlreadyExists", "نام نرخ مالیات از قبل وجود دارد.");

    public static readonly Error DefaultAlreadyExists =
        Error.Conflict("TaxRates.DefaultAlreadyExists", "یک نرخ مالیات پیش فرض فعال از قبل وجود دارد.");

    public static readonly Error ConcurrencyConflict =
        Error.Conflict("TaxRates.ConcurrencyConflict", "نرخ مالیات از زمان بارگذاری تغییر کرده است. لطفا صفحه را به روزرسانی کنید.");

    public static readonly Error InvalidRowVersion =
        Error.Problem("TaxRates.InvalidRowVersion", "نسخه داده ارسال شده نامعتبر است.");
}