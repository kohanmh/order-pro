using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Engagement.Domain;

public static class EngagementErrors
{
    public static readonly Error IdempotencyKeyRequired =
        Error.Problem("Engagement.IdempotencyKeyRequired", "Idempotency key is required");

    public static readonly Error IdempotencyConflict =
        Error.Conflict("Engagement.IdempotencyConflict", "Idempotency key belongs to another payload");

    public static readonly Error AccessTokenRequired =
        Error.Problem("Engagement.AccessTokenRequired", "An access token is required to call Customers");

    public static readonly Error CustomersUnavailable =
        Error.Problem("Engagement.CustomersUnavailable", "Customers could not be reached");

    public static readonly Error NotificationUnavailable =
        Error.Problem("Engagement.NotificationUnavailable", "Notification could not be reached");

    public static readonly Error InvalidRowVersion =
        Error.Problem("Engagement.InvalidRowVersion", "Invalid row version");
}
