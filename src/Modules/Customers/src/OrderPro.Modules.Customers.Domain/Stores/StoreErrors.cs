namespace OrderPro.Modules.Customers.Domain.Stores;

public static class StoreErrors
{
    public static Error NotFound(Guid storeId) =>
        Error.NotFound("Stores.NotFound", $"فروشگاه با شناسه {storeId} یافت نشد.");

    public static readonly Error CustomerNotFound =
        Error.NotFound("Stores.CustomerNotFound", "مشتری یافت نشد.");

    public static readonly Error CityNotFound =
        Error.NotFound("Stores.CityNotFound", "شهر یافت نشد.");

    public static readonly Error InvalidCategories =
        Error.Problem("Stores.InvalidCategories", "یک یا چند گروه فروشگاه معتبر نیستند.");

    public static readonly Error CategoryNotAssigned =
        Error.NotFound("Stores.CategoryNotAssigned", "این دسته بندی به فروشگاه تخصیص داده نشده است.");

    public static readonly Error InvalidDiscountPercent =
        Error.Problem("Stores.InvalidDiscountPercent", "درصد تخفیف باید بین 0 تا 100 باشد.");

    public static readonly Error InvalidLatitude =
        Error.Problem("Stores.InvalidLatitude", "عرض جغرافیایی باید بین -۹۰ تا ۹۰ باشد.");

    public static readonly Error InvalidLongitude =
        Error.Problem("Stores.InvalidLongitude", "طول جغرافیایی باید بین -۱۸۰ تا ۱۸۰ باشد.");

    public static readonly Error ConcurrencyConflict =
        Error.Conflict("Stores.ConcurrencyConflict", "فروشگاه از زمان بارگذاری تغییر کرده است. لطفا صفحه را به روزرسانی کنید.");

    public static readonly Error InvalidRowVersion =
        Error.Problem("Stores.InvalidRowVersion", "نسخه داده ارسال شده نامعتبر است.");

    public static readonly Error CodeAlreadyExists =
        Error.Conflict("Stores.CodeAlreadyExists", "کد فروشگاه از قبل برای این مشتری وجود دارد.");

    public static readonly Error VendorBranchMismatch =
        Error.Problem("Stores.VendorBranchMismatch", "شعبه تامین کننده باید متعلق به تامین کننده انتخاب شده باشد.");

    public static readonly Error VendorIdentifiersRequired =
        Error.Problem("Stores.VendorIdentifiersRequired", "شناسه های فروشگاه، تامین کننده و شعبه الزامی هستند.");

    public static readonly Error VendorBranchMappingNotFound =
        Error.NotFound("Stores.VendorBranchMappingNotFound", "نگاشت شعبه تامین کننده برای این فروشگاه یافت نشد.");

    public static readonly Error InvalidCursor =
        Error.Problem("Stores.InvalidCursor", "مقدار نشانگر (Cursor) نامعتبر است.");

    public static readonly Error VendorBranchEmptySelection =
        Error.Problem("Stores.VendorBranchEmptySelection", "حداقل یک شعبه تامین کننده برای فروشگاه انتخاب کنید.");

    public static readonly Error VendorBranchAlreadyExists =
        Error.Conflict("Stores.VendorBranchAlreadyExists", "نگاشت شعبه تامین کننده فروشگاه از قبل وجود دارد.");

    public static readonly Error VendorBranchDuplicate =
        Error.Problem("Stores.VendorBranchDuplicate", "این شعبه قبلا برای این فروشگاه ثبت شده است.");

    public static readonly Error VendorAlreadyHasBranch =
        Error.Problem("Stores.VendorAlreadyHasBranch", "از هر شرکت پخش فقط یک شعبه برای فروشگاه قابل ثبت است.");

    public static readonly Error EmptySelection =
        Error.Problem("Stores.EmptySelection", "حداقل یک فروشگاه انتخاب کنید.");

    public static readonly Error CodeRequired =
        Error.Problem("Stores.CodeRequired", "کد فروشگاه الزامی است.");

    public static readonly Error VendorBranchAccessRequestDuplicate =
        Error.Problem("Stores.VendorBranchAccessRequestDuplicate", "قبلا برای این فروشگاه درخواست فعالسازی ثبت شده است.");

    public static readonly Error VendorNotFound =
        Error.NotFound("Pricing.VendorNotFound", "این شرکت پخش یافت نشد.");

    public static readonly Error InvalidVerificationId = Error.Problem(
        "Stores.InvalidVerificationId",
        "شناسه تأیید آدرس معتبر نیست.");

    public static readonly Error VerificationExpired = Error.Problem(
        "Stores.VerificationExpired",
        "اعتبارسنجی آدرس منقضی شده است. دوباره کد پستی را استعلام کنید.");

    public static readonly Error VerificationMismatch = Error.Problem(
        "Stores.VerificationMismatch",
        "اطلاعات ثبت فروشگاه با استعلام کد پستی همخوانی ندارد.");
}