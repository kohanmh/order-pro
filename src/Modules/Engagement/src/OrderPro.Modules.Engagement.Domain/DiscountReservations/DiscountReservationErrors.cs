namespace OrderPro.Modules.Engagement.Domain.DiscountReservations;

public static class DiscountReservationErrors
{
    public static readonly Error IdentifiersRequired =
        Error.Problem("DiscountReservations.IdentifiersRequired", "شناسه های رزرو الزامی هستند.");

    public static readonly Error InvalidTotals =
        Error.Problem("DiscountReservations.InvalidTotals", "مجموع مبالغ رزرو نامعتبر است.");

    public static readonly Error InvalidValue =
        Error.Problem("DiscountReservations.InvalidValue", "مقدار الزامی نامعتبر است.");

    public static readonly Error IdempotencyConflict =
        Error.Conflict("DiscountReservations.IdempotencyConflict", "تداخل در کلید یکتای درخواست (Idempotency Key).");

    public static readonly Error Terminal =
        Error.Problem("DiscountReservations.Terminal", "رزرو تخفیف در وضعیت نهایی قرار دارد.");

    public static readonly Error InvalidEntry =
        Error.Problem("DiscountReservations.InvalidEntry", "ورودی رزرو نامعتبر است.");

    public static Error NotFound(Guid reservationId) =>
        Error.NotFound("DiscountReservations.NotFound", $"رزرو تخفیف با شناسه {reservationId} یافت نشد.");

    public static readonly Error OrderAlreadyReserved =
        Error.Conflict("DiscountReservations.OrderAlreadyReserved", "رزرو تخفیف برای این سفارش از قبل وجود دارد.");

    public static readonly Error SchemeChanged =
        Error.Conflict("DiscountReservations.SchemeChanged", "طرح تخفیف در طول فرآیند رزرو تغییر کرده است.");

    public static readonly Error ReservedDiscountMissing =
        Error.Problem("DiscountReservations.ReservedDiscountMissing", "تخفیف رزرو شده یافت نشد.");

    public static readonly Error QuoteSnapshotInvalid =
        Error.Problem("DiscountReservations.QuoteSnapshotInvalid", "اطلاعات ثبت شده (Snapshot) پیشنهاد قیمت نامعتبر است.");

    public static readonly Error ReservationBusy =
        Error.Conflict("Discounts.ReservationBusy", "در حال حاضر امکان نهایی سازی تخفیف وجود ندارد. لطفا چند لحظه دیگر تلاش کنید.");

    public static readonly Error ReservationTimeout =
        Error.Conflict("Discounts.ReservationTimeout", "رزرو تخفیف در زمان مجاز انجام نشد. لطفاً دوباره تلاش کنید.");
}
