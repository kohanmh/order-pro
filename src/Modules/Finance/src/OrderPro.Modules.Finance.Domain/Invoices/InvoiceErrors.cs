namespace OrderPro.Modules.Finance.Domain.Invoices;

public static class InvoiceErrors
{
    public static Error NotFound(Guid invoiceId) =>
        Error.NotFound("Invoices.NotFound", $"فاکتور با شناسه {invoiceId} یافت نشد.");

    public static readonly Error IdentifiersRequired =
        Error.Problem("Invoices.IdentifiersRequired", "شناسه های فاکتور الزامی هستند.");

    public static readonly Error InvalidLine =
        Error.Problem("Invoices.InvalidLine", "مقادیر ردیف فاکتور نامعتبر است.");

    public static readonly Error CannotReceivePayment =
        Error.Problem("Invoices.CannotReceivePayment", "فقط فاکتور نهایی صادر شده می تواند پرداخت دریافت کند.");

    public static readonly Error InvalidPayment =
        Error.Problem("Invoices.InvalidPayment", "مبلغ پرداخت بیش از موجودی فاکتور است یا نامعتبر می باشد.");

    public static readonly Error InvalidReversal =
        Error.Problem("Invoices.InvalidReversal", "مبلغ برگشتی بیش از مبلغ پرداخت شده است یا نامعتبر می باشد.");

    public static readonly Error CannotFinalize =
        Error.Problem("Invoices.CannotFinalize", "این نوع فاکتور قابل نهایی شدن نیست.");

    public static readonly Error InvalidStatus =
        Error.Problem("Invoices.InvalidStatus", "مجموع مبالغ پرداخت فاکتور نامعتبر است.");

    public static readonly Error InvalidDocumentStatus =
        Error.Problem("Invoices.InvalidDocumentStatus", "مجموع مبالغ اعتباری نامعتبر است.");

    public static readonly Error InvalidIdempotencyKey =
        Error.Problem("Invoices.InvalidIdempotencyKey", "کلید یکتای درخواست (Idempotency Key) نامعتبر است.");

    public static readonly Error InvalidPaymentEntry =
        Error.Problem("PaymentLedger.InvalidEntry", "مقادیر دفتر پرداخت نامعتبر است.");

    public static readonly Error InvalidCurrency =
        Error.Problem("Invoices.InvalidCurrency", "واحد پول الزامی است.");

    public static readonly Error AlreadyExists =
        Error.Conflict("Invoices.AlreadyExists", "یک فاکتور برای این سفارش از قبل وجود دارد.");

    public static readonly Error IdempotencyConflict =
        Error.Conflict("Invoices.IdempotencyConflict", "کلید یکتای درخواست متعلق به عملیات دیگری است.");

    public static readonly Error WriteConflict =
        Error.Conflict("Invoices.WriteConflict", "یک تداخل نوشتن هم زمان در بخش مالی شناسایی شد.");

    public static readonly Error PaymentNotFound =
        Error.NotFound("Payments.NotFound", "پرداخت یافت نشد.");

    public static readonly Error ReversalExceedsPayment =
        Error.Problem("Payments.ReversalExceedsPayment", "مبلغ برگشتی بیش از مبلغ باقیمانده پرداخت است.");

    public static readonly Error AlreadyVoid =
        Error.Problem("Invoices.AlreadyVoid", "فاکتور قبلا باطل شده است.");

    public static readonly Error CannotVoidSettled =
        Error.Problem("Invoices.CannotVoidSettled", "فاکتور دارای پرداخت یا سند بستانکاری قابل ابطال نیست.");

    public static readonly Error VoidReasonRequired =
        Error.Problem("Invoices.VoidReasonRequired", "دلیل ابطال الزامی است.");

    public static readonly Error VoidRequired =
        Error.Problem("Invoices.VoidRequired", "نام کاربر و دلیل برای ابطال الزامی است.");

    public static readonly Error CannotVoidWithPayments =
        Error.Problem("Invoices.CannotVoidWithPayments", "فاکتور دارای پرداخت قابل ابطال نیست.");

    public static readonly Error CannotVoidWithCreditNotes =
        Error.Problem("Invoices.CannotVoidWithCreditNotes", "فاکتور دارای سند بستانکاری قابل ابطال نیست.");
}
