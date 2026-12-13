namespace OrderPro.Modules.Engagement.Domain.Promotions;

public static class PromotionErrors
{
    public static readonly Error IdentifiersRequired =
        Error.Problem("Promotions.IdentifiersRequired", "شناسه های پروموشن الزامی هستند.");

    public static readonly Error InvalidConfiguration =
        Error.Problem("Promotions.InvalidConfiguration", "پیکربندی پروموشن نامعتبر است.");

    public static readonly Error InvalidPercent =
        Error.Problem("Promotions.InvalidPercent", "مقدار درصد نمی تواند از 100 بیشتر باشد.");

    public static readonly Error CapacityUnavailable =
        Error.Problem("Promotions.CapacityUnavailable", "ظرفیت پروموشن در دسترس نیست.");

    public static readonly Error ReservationUnavailable =
        Error.Problem("Promotions.ReservationUnavailable", "ظرفیت رزرو در دسترس نیست.");

    public static readonly Error IdempotencyRequired =
        Error.Problem("Promotions.IdempotencyRequired", "کلید و اثر انگشت یکتای درخواست (Idempotency Key و Fingerprint) الزامی هستند.");

    public static readonly Error AttributionMismatch =
        Error.Problem("Promotions.AttributionMismatch", "اطلاعات سفارش و مشتری باید با هم ارائه شوند.");

    public static readonly Error CannotCommitReleased =
        Error.Problem("Promotions.CannotCommitReleased", "رزرو آزاد شده را نمی توان نهایی کرد.");

    public static readonly Error CannotReleaseCommitted =
        Error.Problem("Promotions.CannotReleaseCommitted", "رزرو نهایی شده را نمی توان آزاد کرد.");

    public static readonly Error CodeAlreadyExists =
        Error.Conflict("Promotions.CodeAlreadyExists", "کد پروموشن از قبل وجود دارد.");

    public static Error NotFound(Guid promotionId) =>
        Error.NotFound("Promotions.NotFound", $"پروموشن با شناسه {promotionId} یافت نشد.");

    public static readonly Error ConcurrencyConflict =
        Error.Conflict("Promotions.ConcurrencyConflict", "پروموشن از زمان بارگذاری تغییر کرده است. لطفا صفحه را به روزرسانی کنید.");

    public static readonly Error CodeNotFound =
        Error.NotFound("Promotions.CodeNotFound", "پروموشن یافت نشد.");

    public static Error ReservationNotFound(Guid reservationId) =>
        Error.NotFound("Promotions.ReservationNotFound", $"رزرو پروموشن با شناسه {reservationId} یافت نشد.");

    public static readonly Error NotEligible =
        Error.Problem("Promotions.NotEligible", "پروموشن واجد شرایط نیست یا ظرفیت آن به پایان رسیده است.");
}
