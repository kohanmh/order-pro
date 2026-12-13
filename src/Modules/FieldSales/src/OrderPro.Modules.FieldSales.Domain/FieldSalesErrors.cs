using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.FieldSales.Domain;

public static class FieldSalesErrors
{
    public static readonly Error ConcurrencyConflict =
        Error.Problem("FieldSales.ConcurrencyConflict", "داده ها از زمان بارگذاری تغییر کرده اند. لطفا صفحه را به روزرسانی کنید.");

    public static readonly Error InvalidRowVersion =
        Error.Problem("FieldSales.InvalidRowVersion", "نسخه داده ارسال شده نامعتبر است.");

    public static readonly Error IdempotencyConflict =
        Error.Conflict("FieldSales.IdempotencyConflict", "درخواست تکراری با داده های متفاوت ارسال شده است.");

    public static readonly Error InvalidCursor =
        Error.Problem("FieldSales.InvalidCursor", "مقدار نشانگر (Cursor) همگام سازی نامعتبر است.");
}
