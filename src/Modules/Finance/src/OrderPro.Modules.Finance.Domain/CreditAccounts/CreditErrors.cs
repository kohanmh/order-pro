namespace OrderPro.Modules.Finance.Domain.CreditAccounts;

public static class CreditErrors
{
    public static readonly Error IdentifiersRequired =
        Error.Problem("Credits.IdentifiersRequired", "شناسه حساب و مشتری الزامی است.");

    public static readonly Error InvalidTotals =
        Error.Problem("Credits.InvalidTotals", "مجموع اعتبار باید در محدوده سقف اعتبار باشد.");

    public static readonly Error InvalidAmount =
        Error.Problem("Credits.InvalidAmount", "مبلغ باید بزرگتر از صفر باشد.");

    public static readonly Error InsufficientCredit =
        Error.Problem("Credits.InsufficientCredit", "اعتبار مشتری کافی نیست.");

    public static readonly Error CommitExceedsReserved =
        Error.Problem("Credits.CommitExceedsReserved", "مبلغ ثبت نهایی از اعتبار رزرو شده بیشتر است.");

    public static readonly Error ReleaseExceedsReserved =
        Error.Problem("Credits.ReleaseExceedsReserved", "مبلغ آزاد شده از اعتبار رزرو شده بیشتر است.");

    public static readonly Error AdjustmentInvalid =
        Error.Problem("Credits.AdjustmentInvalid", "اعتبار تعدیل شده باید در محدوده سقف اعتبار باشد.");

    public static readonly Error AdjustmentUnchanged =
        Error.Problem("Credits.AdjustmentUnchanged", "اعتبار تعدیل شده باید با مقدار فعلی متفاوت باشد.");

    public static readonly Error ReservationNotReserved =
        Error.Problem("Credits.ReservationNotReserved", "فقط اعتبار رزرو شده قابل ثبت نهایی یا آزادسازی است.");

    public static readonly Error InvalidIdempotencyKey =
        Error.Problem("Credits.InvalidIdempotencyKey", "کلید یکتای درخواست (Idempotency Key) نامعتبر است.");

    public static Error NotFound(Guid id) =>
        Error.NotFound("Credits.NotFound", $"حساب اعتباری با شناسه {id} یافت نشد.");

    public static readonly Error AccountNotFound =
        Error.NotFound("Credits.AccountNotFound", "حساب اعتباری یافت نشد.");

    public static readonly Error ReservationNotFound =
        Error.NotFound("Credits.ReservationNotFound", "رزرو اعتبار یافت نشد.");

    public static readonly Error AlreadyExists =
        Error.Conflict("Credits.AlreadyExists", "حساب اعتباری از قبل وجود دارد.");

    public static readonly Error IdempotencyConflict =
        Error.Conflict("Credits.IdempotencyConflict", "کلید یکتای درخواست متعلق به عملیات دیگری است.");

    public static readonly Error WriteConflict =
        Error.Conflict("Credits.WriteConflict", "یک تداخل نوشتن هم زمان در بخش مالی شناسایی شد.");
}