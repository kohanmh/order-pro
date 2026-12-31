namespace OrderPro.Modules.Finance.Domain.CreditNotes;

public static class CreditNoteErrors
{
    public static readonly Error InvalidValues =
        Error.Problem("CreditNotes.InvalidValues", "مقادیر سند بستانکاری نامعتبر است.");

    public static readonly Error AlreadyVoid =
        Error.Problem("CreditNotes.AlreadyVoid", "سند بستانکاری قبلا باطل شده است.");

    public static readonly Error VoidRequired =
        Error.Problem("CreditNotes.VoidRequired", "نام کاربر و دلیل برای ابطال الزامی است.");

    public static readonly Error InvalidLine =
        Error.Problem("CreditNotes.InvalidLine", "مقادیر ردیف سند بستانکاری نامعتبر است.");

    public static readonly Error NotFound =
        Error.NotFound("CreditNotes.NotFound", "سند بستانکاری یافت نشد.");

    public static readonly Error IdempotencyConflict =
        Error.Conflict("CreditNotes.IdempotencyConflict", "کلید یکتای درخواست متعلق به عملیات دیگری است.");

    public static readonly Error WriteConflict =
        Error.Conflict("CreditNotes.WriteConflict", "یک تداخل نوشتن هم زمان در بخش مالی شناسایی شد.");

    public static readonly Error ConcurrencyConflict =
        Error.Problem("CreditNotes.ConcurrencyConflict", "داده از زمان بارگذاری تغییر کرده است. لطفا صفحه را به روزرسانی کنید");

    public static readonly Error InvalidRowVersion =
        Error.Problem("CreditNotes.InvalidRowVersion", "نسخه داده ارسال شده نامعتبر است.");

    public static readonly Error LineExceedsOriginal =
        Error.Problem("CreditNotes.LineExceedsOriginal", "مبلغ ردیف از فاکتور اصلی بیشتر است.");

    public static readonly Error ExceedsInvoiceBalance =
        Error.Problem("CreditNotes.ExceedsInvoiceBalance", "مبلغ سند بستانکاری از موجودی فاکتور بیشتر است.");

    public static readonly Error InvalidLineCount =
        Error.Problem("CreditNotes.InvalidLineCount", "سند بستانکاری باید بین 1 تا 500 ردیف داشته باشد.");
}
