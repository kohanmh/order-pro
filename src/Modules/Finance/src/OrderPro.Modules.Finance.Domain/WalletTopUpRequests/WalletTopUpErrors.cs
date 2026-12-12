namespace OrderPro.Modules.Finance.Domain.WalletTopUpRequests;

public static class WalletTopUpErrors
{
    public static readonly Error IdentifiersRequired =
        Error.Problem("WalletTopUps.IdentifiersRequired", "شناسه های لازم برای شارژ کیف پول الزامی هستند.");

    public static readonly Error InvalidAmount =
        Error.Problem("WalletTopUps.InvalidAmount", "مبلغ شارژ باید یک عدد مثبت باشد.");

    public static readonly Error InvalidIdentity =
        Error.Problem("WalletTopUps.InvalidIdentity", "شناسه یکتای درخواست (Idempotency) نامعتبر است.");

    public static readonly Error InvalidReceiptKey =
        Error.Problem("WalletTopUps.InvalidReceiptKey", "شناسه فایل رسید نامعتبر است.");

    public static readonly Error AlreadyReviewed =
        Error.Problem("WalletTopUps.AlreadyReviewed", "این درخواست شارژ قبلا بررسی شده است.");

    public static readonly Error InvalidTransaction =
        Error.Problem("WalletTransactions.InvalidValues", "اطلاعات تراکنش کیف پول نامعتبر است.");

    public static readonly Error NotFound =
        Error.NotFound("WalletTopUps.NotFound", "درخواست شارژ کیف پول یافت نشد.");

    public static readonly Error ReceiptNotFound =
        Error.NotFound("WalletTopUps.ReceiptNotFound", "فایل رسید یافت نشد.");

    public static readonly Error ReceiptInvalid =
        Error.Problem("WalletTopUps.ReceiptInvalid", "فایل رسید نامعتبر است.");

    public static readonly Error ReceiptTooLarge =
        Error.Problem("WalletTopUps.ReceiptTooLarge", "حجم فایل رسید بیش از حد مجاز است.");

    public static readonly Error ReceiptStoreUnavailable =
        Error.Problem("WalletTopUps.ReceiptStoreUnavailable", "سرویس ذخیره سازی رسید در حال حاضر در دسترس نیست.");

    public static readonly Error IdempotencyConflict =
        Error.Conflict("WalletTopUps.IdempotencyConflict", "کلید یکتای درخواست متعلق به عملیات شارژ دیگری است.");

    public static readonly Error WriteConflict =
        Error.Conflict("WalletTopUps.WriteConflict", "تداخل در ثبت اطلاعات مالی رخ داده است. لطفا دوباره تلاش کنید.");

    public static readonly Error ConcurrencyConflict =
        Error.Problem("WalletTopUps.ConcurrencyConflict", "اطلاعات از زمان بارگذاری تغییر کرده است. لطفا صفحه را به روزرسانی کنید.");

    public static readonly Error InvalidRowVersion =
        Error.Problem("WalletTopUps.InvalidRowVersion", "نسخه داده ارسال شده (RowVersion) نامعتبر است.");
}