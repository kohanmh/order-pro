namespace OrderPro.Modules.Pricing.Domain.Vendors;

public static class VendorErrors
{
    public static Error NotFound(Guid vendorId) =>
        Error.NotFound("Vendors.NotFound", $"تامین کننده با شناسه {vendorId} یافت نشد.");

    public static readonly Error CodeAlreadyExists =
        Error.Conflict("Vendors.CodeAlreadyExists", "کد تامین کننده از قبل وجود دارد.");

    public static readonly Error ConcurrencyConflict =
        Error.Conflict("Vendors.ConcurrencyConflict", "اطلاعات تامین کننده از زمان بارگذاری تغییر کرده است. لطفا صفحه را به روزرسانی کنید.");

    public static readonly Error InvalidCursor =
        Error.Problem("Vendors.InvalidCursor", "مقدار نشانگر (Cursor) نامعتبر است.");

    public static readonly Error InvalidImagePath =
        Error.Problem("Vendors.InvalidImagePath", "مسیر تصویر نامعتبر است.");

    public static readonly Error ImageNotFound =
        Error.NotFound("Vendors.ImageNotFound", "تصویر بارگذاری شده یافت نشد.");
}
