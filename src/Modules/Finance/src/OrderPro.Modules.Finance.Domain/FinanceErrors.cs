namespace OrderPro.Modules.Finance.Domain;

public static class FinanceErrors
{
    public static readonly Error ConcurrencyConflict =
        Error.Problem("Finance.ConcurrencyConflict", "داده ها از زمان بارگذاری تغییر کرده اند. لطفا صفحه را به روزرسانی کنید.");

    public static readonly Error InvalidRowVersion =
        Error.Problem("Finance.InvalidRowVersion", "نسخه داده ارسال شده (Row Version) نامعتبر است.");

    public static readonly Error IdempotencyConflict =
        Error.Conflict("Finance.IdempotencyConflict", "کلید یکتای درخواست (Idempotency Key) قبلا برای عملیات دیگری استفاده شده است.");

    public static readonly Error WriteConflict =
        Error.Conflict("Finance.WriteConflict", "یک عملیات مالی همزمان با درخواست شما شناسایی شد. لطفا دوباره تلاش کنید.");
}
