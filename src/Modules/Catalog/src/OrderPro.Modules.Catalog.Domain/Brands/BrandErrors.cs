namespace OrderPro.Modules.Catalog.Domain.Brands;

public static class BrandErrors
{
    public static Error NotFound(Guid brandId) =>
        Error.NotFound("Brands.NotFound", $"برند با شناسه {brandId} یافت نشد.");

    public static readonly Error SlugAlreadyExists =
        Error.Conflict("Brands.SlugAlreadyExists", "شناسه یکتای (Slug) برند از قبل وجود دارد.");

    public static readonly Error ConcurrencyConflict =
        Error.Conflict("Brands.ConcurrencyConflict", "برند از زمان بارگذاری تغییر کرده است. لطفا صفحه را به روزرسانی کنید.");

    public static readonly Error InvalidRowVersion =
        Error.Problem("Brands.InvalidRowVersion", "نسخه داده ارسال شده نامعتبر است.");

    public static readonly Error IdempotencyKeyRequired =
        Error.Problem("Brands.IdempotencyKeyRequired", "کلید یکتای درخواست (Idempotency Key) الزامی است.");

    public static readonly Error IdempotencyConflict =
        Error.Conflict("Brands.IdempotencyConflict", "کلید یکتای درخواست متعلق به داده های دیگری است.");

    public static readonly Error InvalidCursor =
        Error.Problem("Brands.InvalidCursor", "مقدار نشانگر (Cursor) نامعتبر است.");

    public static readonly Error InvalidImagePath =
        Error.Problem("Brands.InvalidImagePath", "مسیر تصویر نامعتبر است.");

    public static readonly Error ImageNotFound =
        Error.NotFound("Brands.ImageNotFound", "تصویر آپلود شده یافت نشد.");

    public static readonly Error EmptySelection =
        Error.Problem("Brands.EmptySelection", "حداقل یک برند را انتخاب کنید.");

    public static readonly Error SlugRequired =
        Error.Problem("Brands.SlugRequired", "شناسه یکتای (Slug) برند الزامی است.");
}
