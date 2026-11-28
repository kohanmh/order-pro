
using OrderPro.Modules.Identity.Domain.Otps;
namespace OrderPro.Modules.Identity.Domain.PushSubscriptions;

public static class PushSubscriptionErrors
{
    public static readonly Error UserRequired =
        Error.Problem("PushSubscriptions.UserRequired", "A user is required for a push subscription.");

    public static readonly Error InvalidKeys =
        Error.Problem(
            "PushSubscriptions.InvalidKeys",
            "A HTTPS endpoint and Web Push p256dh/auth keys are required.");

    public static Error NotFound(Guid id) =>
        Error.NotFound("PushSubscriptions.NotFound", $"The push subscription {id} was not found.");
}
