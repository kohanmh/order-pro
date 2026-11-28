
namespace OrderPro.Modules.Engagement.Domain.DiscountReservations;

public static class DiscountReservationErrors
{
    public static readonly Error IdentifiersRequired =
        Error.Problem("DiscountReservations.IdentifiersRequired", "Reservation identifiers are required");

    public static readonly Error InvalidTotals =
        Error.Problem("DiscountReservations.InvalidTotals", "Reservation totals are invalid");

    public static readonly Error InvalidValue =
        Error.Problem("DiscountReservations.InvalidValue", "Required value is invalid");

    public static readonly Error IdempotencyConflict =
        Error.Conflict("DiscountReservations.IdempotencyConflict", "idempotency_conflict");

    public static readonly Error Terminal =
        Error.Problem("DiscountReservations.Terminal", "discount_reservation_terminal");

    public static readonly Error InvalidEntry =
        Error.Problem("DiscountReservations.InvalidEntry", "Reservation entry is invalid");

    public static Error NotFound(Guid reservationId) =>
        Error.NotFound(
            "DiscountReservations.NotFound",
            $"The discount reservation with the identifier {reservationId} was not found");

    public static readonly Error OrderAlreadyReserved =
        Error.Conflict("DiscountReservations.OrderAlreadyReserved", "order_discount_reservation_exists");

    public static readonly Error SchemeChanged =
        Error.Problem("DiscountReservations.SchemeChanged", "discount_changed_during_reservation");

    public static readonly Error ReservedDiscountMissing =
        Error.Problem("DiscountReservations.ReservedDiscountMissing", "reserved_discount_missing");

    public static readonly Error QuoteSnapshotInvalid =
        Error.Problem("DiscountReservations.QuoteSnapshotInvalid", "discount_quote_snapshot_invalid");
}
