using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Domain.Users.ValueObjects;
namespace OrderPro.Modules.Identity.Domain.PushSubscriptions;

public sealed class PushSubscription : AggregateRoot<Guid>
{
    private PushSubscription() { }

    private PushSubscription(Guid id) : base(id) { }

    public Guid UserId { get; private set; }
    public string Endpoint { get; private set; } = string.Empty;
    public string P256dh { get; private set; } = string.Empty;
    public string Auth { get; private set; } = string.Empty;
    public bool IsActive { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }

    public static Result<PushSubscription> Register(
        Guid userId,
        string endpoint,
        string p256dh,
        string auth,
        DateTime now)
    {
        Result<(string Endpoint, string P256dh, string Auth)> keys = Normalize(endpoint, p256dh, auth);
        if (keys.IsFailure)
        {
            return Result.Failure<PushSubscription>(keys.Error);
        }

        if (userId == Guid.Empty)
        {
            return Result.Failure<PushSubscription>(PushSubscriptionErrors.UserRequired);
        }

        return new PushSubscription(Guid.NewGuid())
        {
            UserId = userId,
            Endpoint = keys.Value.Endpoint,
            P256dh = keys.Value.P256dh,
            Auth = keys.Value.Auth,
            IsActive = true,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };
    }

    public Result Rebind(Guid userId, string p256dh, string auth, DateTime now)
    {
        if (userId == Guid.Empty)
        {
            return Result.Failure(PushSubscriptionErrors.UserRequired);
        }

        Result<(string Endpoint, string P256dh, string Auth)> keys = Normalize(Endpoint, p256dh, auth);
        if (keys.IsFailure)
        {
            return Result.Failure(keys.Error);
        }

        UserId = userId;
        P256dh = keys.Value.P256dh;
        Auth = keys.Value.Auth;
        IsActive = true;
        UpdatedAtUtc = now;
        return Result.Success();
    }

    public void Deactivate(DateTime now)
    {
        IsActive = false;
        UpdatedAtUtc = now;
    }

    private static Result<(string Endpoint, string P256dh, string Auth)> Normalize(
        string endpoint,
        string p256dh,
        string auth)
    {
        string normalizedEndpoint = (endpoint ?? string.Empty).Trim();
        string normalizedP256dh = (p256dh ?? string.Empty).Trim();
        string normalizedAuth = (auth ?? string.Empty).Trim();
        if (normalizedEndpoint.Length is 0 or > 500
            || !Uri.TryCreate(normalizedEndpoint, UriKind.Absolute, out Uri? uri)
            || uri.Scheme != Uri.UriSchemeHttps
            || normalizedP256dh.Length is 0 or > 255
            || normalizedAuth.Length is 0 or > 255)
        {
            return Result.Failure<(string, string, string)>(PushSubscriptionErrors.InvalidKeys);
        }

        return (normalizedEndpoint, normalizedP256dh, normalizedAuth);
    }
}
