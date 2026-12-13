namespace OrderPro.Modules.Inventory.Domain;

public static class InventoryErrors
{
    public static readonly Error IdempotencyKeyRequired =
        Error.Problem("Inventory.IdempotencyKeyRequired", "کلید یکتای درخواست (Idempotency Key) الزامی است.");

    public static readonly Error IdempotencyConflict =
        Error.Conflict("Inventory.IdempotencyConflict", "درخواست تکراری با داده های متفاوت ارسال شده است.");

    public static readonly Error ConcurrencyConflict =
        Error.Problem("Inventory.ConcurrencyConflict", "نسخه داده از زمان بارگذاری تغییر کرده است. لطفا صفحه را به روزرسانی کنید.");

    public static readonly Error InvalidRowVersion =
        Error.Problem("Inventory.InvalidRowVersion", "نسخه داده ارسال شده نامعتبر است.");

    public static readonly Error SnapshotNotFound =
        Error.NotFound("Inventory.SnapshotNotFound", "اطلاعات ثبت شده (Snapshot) مربوط به سفارش یافت نشد.");
}
