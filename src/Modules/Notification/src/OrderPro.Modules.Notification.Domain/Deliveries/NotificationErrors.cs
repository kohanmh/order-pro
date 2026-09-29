using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Notification.Domain.Deliveries;

public static class NotificationErrors
{
    public static readonly Error RecipientsRequired =
        Error.Problem("Notification.RecipientsRequired", "At least one recipient is required.");

    public static readonly Error InvalidPayload =
        Error.Problem("Notification.InvalidPayload", "The notification payload is invalid.");

    public static readonly Error IdentityUnavailable =
        Error.Problem("Notification.IdentityUnavailable", "Identity contacts could not be loaded.");

    public static readonly Error AccessTokenRequired =
        Error.Problem("Notification.AccessTokenRequired", "An access token is required.");

    public static readonly Error IdempotencyConflict =
        Error.Conflict("Notification.IdempotencyConflict", "The idempotency key was reused with a different payload.");

    public static readonly Error DirectoryUnavailable =
        Error.Problem("Notification.DirectoryUnavailable", "The recipient directory is unavailable.");
}
