namespace OrderPro.Modules.Finance.Domain.ReconciliationRuns;

public static class ReconciliationErrors
{
    public static readonly Error NotFound =
        Error.NotFound("Reconciliation.NotFound", "روند مغایرت گیری یافت نشد.");

    public static readonly Error IssueNotFound =
        Error.NotFound("Reconciliation.IssueNotFound", "مشکل مغایرت یافت نشد.");

    public static readonly Error InvalidActor =
        Error.Problem("Reconciliation.InvalidActor", "شناسه کاربر الزامی است.");

    public static readonly Error InvalidNote =
        Error.Problem("Reconciliation.InvalidNote", "یادداشت مربوط به رفع مشکل الزامی است.");

    public static readonly Error AlreadyResolved =
        Error.Problem("Reconciliation.AlreadyResolved", "این مشکل قبلا برطرف شده است.");

    public static readonly Error InvalidRowVersion =
        Error.Problem("Reconciliation.InvalidRowVersion", "نسخه داده ارسال شده نامعتبر است.");

    public static readonly Error ConcurrencyConflict =
        Error.Problem("Reconciliation.ConcurrencyConflict", "داده ها تغییر کرده اند. لطفا صفحه را به روزرسانی کنید.");

    public static readonly Error WriteConflict =
        Error.Conflict("Reconciliation.WriteConflict", "یک عملیات مالی همزمان شناسایی شد. لطفا دوباره تلاش کنید.");
}
