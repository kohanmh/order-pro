using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Domain;

namespace OrderPro.Modules.Ordering.Application.Carts;

internal static class EngagementDiscountReservationErrors
{
    internal static Error Map(string? errorCode)
    {
        if (string.IsNullOrWhiteSpace(errorCode))
        {
            return OrderingErrors.DiscountReservationFailed;
        }

        return errorCode switch
        {
            "Discounts.ReservationBusy" or "Discounts.ReservationTimeout" or "Discounts.ConcurrencyConflict"
                => Error.Conflict(errorCode, "در حال حاضر امکان نهایی سازی تخفیف وجود ندارد. لطفا چند لحظه دیگر تلاش کنید."),
            "DiscountReservations.SchemeChanged"
                => Error.Conflict(errorCode, "شرایط تخفیف تغییر کرده است. پیش فاکتور را مجددا بررسی کنید."),
            "Discounts.CapacityExhausted"
                => Error.Conflict(errorCode, "سهمیه یا ظرفیت این طرح تخفیف به پایان رسیده است."),
            "DiscountReservations.OrderAlreadyReserved" or "DiscountReservations.IdempotencyConflict"
                => Error.Conflict(errorCode, "رزرو تخفیف برای این سفارش از قبل وجود دارد."),
            _ when errorCode.StartsWith("Discounts.", StringComparison.Ordinal)
                || errorCode.StartsWith("DiscountReservations.", StringComparison.Ordinal)
                => Error.Problem(errorCode, "رزرو تخفیف با خطا مواجه شد."),
            _ => OrderingErrors.DiscountReservationFailed
        };
    }
}
