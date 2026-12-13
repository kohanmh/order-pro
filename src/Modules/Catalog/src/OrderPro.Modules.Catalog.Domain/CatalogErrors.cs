namespace OrderPro.Modules.Catalog.Domain;

public static class CatalogErrors
{
    public static readonly Error IdempotencyKeyRequired =
        Error.Problem("Catalog.IdempotencyKeyRequired", "کلید یکتای درخواست (Idempotency Key) الزامی است.");

    public static readonly Error IdempotencyConflict =
        Error.Conflict("Catalog.IdempotencyConflict", "کلید یکتای درخواست متعلق به داده دیگری است.");

    public static readonly Error InvalidRowVersion =
        Error.Problem("Catalog.InvalidRowVersion", "نسخه داده ارسال شده نامعتبر است.");
}
