
namespace OrderPro.Modules.Engagement.Domain.Promotions;

public static class PromotionErrors
{
    public static readonly Error IdentifiersRequired =
        Error.Problem("Promotions.IdentifiersRequired", "Promotion identifiers are required");

    public static readonly Error InvalidConfiguration =
        Error.Problem("Promotions.InvalidConfiguration", "Promotion configuration is invalid");

    public static readonly Error InvalidPercent =
        Error.Problem("Promotions.InvalidPercent", "Percent value cannot exceed 100");

    public static readonly Error CapacityUnavailable =
        Error.Problem("Promotions.CapacityUnavailable", "Promotion capacity is unavailable");

    public static readonly Error ReservationUnavailable =
        Error.Problem("Promotions.ReservationUnavailable", "Reservation capacity is unavailable");

    public static readonly Error IdempotencyRequired =
        Error.Problem("Promotions.IdempotencyRequired", "Idempotency key and fingerprint are required");

    public static readonly Error AttributionMismatch =
        Error.Problem("Promotions.AttributionMismatch", "Order and customer attribution must be supplied together");

    public static readonly Error CannotCommitReleased =
        Error.Problem("Promotions.CannotCommitReleased", "Released reservation cannot be committed");

    public static readonly Error CannotReleaseCommitted =
        Error.Problem("Promotions.CannotReleaseCommitted", "Committed reservation cannot be released");

    public static readonly Error CodeAlreadyExists =
        Error.Conflict("Promotions.CodeAlreadyExists", "Promotion code already exists");

    public static Error NotFound(Guid promotionId) =>
        Error.NotFound("Promotions.NotFound", $"The promotion with the identifier {promotionId} was not found");

    public static readonly Error ConcurrencyConflict =
        Error.Conflict("Promotions.ConcurrencyConflict", "Promotion changed since it was loaded");

    public static readonly Error CodeNotFound =
        Error.NotFound("Promotions.CodeNotFound", "Promotion was not found");

    public static Error ReservationNotFound(Guid reservationId) =>
        Error.NotFound(
            "Promotions.ReservationNotFound",
            $"The promotion reservation with the identifier {reservationId} was not found");

    public static readonly Error NotEligible =
        Error.Problem("Promotions.NotEligible", "Promotion is ineligible or exhausted");
}
