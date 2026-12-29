namespace OrderPro.Modules.Pricing.Domain;

public static class PricingErrors
{
    public static readonly Error IdempotencyKeyRequired =
        Error.Problem("Pricing.IdempotencyKeyRequired", "کلید یکتای درخواست الزامی است.");

    public static readonly Error IdempotencyConflict =
        Error.Conflict("Pricing.IdempotencyConflict", "کلید یکتای درخواست متعلق به داده دیگری است.");

    public static readonly Error InvalidRowVersion =
        Error.Problem("Pricing.InvalidRowVersion", "نسخه داده ارسال شده نامعتبر است.");

    public static readonly Error InvalidPricingScope =
        Error.Problem("Pricing.InvalidPricingScope", "محدوده قیمت گذاری به دلیل عدم مالکیت مشتری یا فروشگاه رد شد.");

    public static readonly Error CustomerStoreAccessDenied =
        Error.Problem("Pricing.CustomerStoreAccessDenied", "دسترسی مشتری به فروشگاه رد شد.");

    public static readonly Error OrderableBranchVendorMappingMissing =
        Error.Problem(
            "Pricing.OrderableBranchVendorMappingMissing",
            "داده های شعب قابل سفارش، تامین کننده مربوط به هر شعبه را به همراه ندارد.");

    public static readonly Error OrderableBranchAmbiguous =
        Error.Problem(
            "Pricing.OrderableBranchAmbiguous",
            "برای یک تامین کننده بیش از یک شعبه قابل سفارش وجود دارد.");

    public static readonly Error VisitorSalesScopeUnavailable =
        Error.Problem("Pricing.VisitorSalesScopeUnavailable", "محدودیت های فروش ویزیتور در دسترس نیست.");

    public static readonly Error VisitorProductAccessDenied =
        Error.Unauthorized("Pricing.VisitorProductAccessDenied", "محصول خارج از خط فروش ویزیتور است.");

    public static readonly Error VisitorBranchAccessDenied =
        Error.Unauthorized("Pricing.VisitorBranchAccessDenied", "شعبه تامین کننده خارج از محدوده تخصیص یافته به ویزیتور است.");

    public static readonly Error PriceNotFound =
        Error.NotFound("Pricing.PriceNotFound", "هیچ قیمت مؤثر تامین کننده ای برای محدوده و زمان درخواستی وجود ندارد.");

    public static readonly Error BulkSizeInvalid =
        Error.Problem("Pricing.BulkSizeInvalid", "حجم دسته باید بین 1 تا 500 باشد.");

    public static readonly Error ProductOfferRequestInvalid =
        Error.Problem("Pricing.ProductOfferRequestInvalid", "درخواست پیشنهاد محصول نامعتبر است.");

    public static readonly Error FileRequired =
        Error.Problem("Pricing.FileRequired", "ارسال فایل تصویر الزامی است.");

    public static readonly Error FileTooLarge =
        Error.Problem("Pricing.FileTooLarge", "حجم تصویر بیش از حد مجاز است.");

    public static readonly Error FileTypeNotAllowed =
        Error.Problem("Pricing.FileTypeNotAllowed", "نوع تصویر مجاز نیست.");

    public static readonly Error InvalidUploadGroup =
        Error.Problem("Pricing.InvalidUploadGroup", "گروه بارگذاری مجاز نیست.");

    public static readonly Error TempFileRequired =
        Error.Problem("Pricing.TempFileRequired", "فقط فایل های موجود در پوشه موقت قابل حذف هستند.");

    public static readonly Error TempFileNotFound =
        Error.NotFound("Pricing.TempFileNotFound", "فایل موقت یافت نشد.");
}
