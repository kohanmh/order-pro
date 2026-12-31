using System.Text.Json;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Notification.Domain.Deliveries;

public sealed class Delivery : AggregateRoot<Guid>
{
    public const int MaxAttempts = 3;
    public const int MaxLastErrorLength = 4000;
    private static readonly JsonSerializerOptions PushJson = new(JsonSerializerDefaults.Web);

    private Delivery()
    {
    }
    private Delivery(
        Guid id,
        NotificationChannel channel,
        NotificationPurpose purpose,
        Guid? userId,
        Guid? subscriptionId,
        string destination,
        string payloadJson,
        string? correlationId,
        string idempotencyKey,
        string? actor,
        DateTime now) : base(id)
    {
        Channel = channel;
        Purpose = purpose;
        UserId = userId;
        SubscriptionId = subscriptionId;
        Destination = destination;
        PayloadJson = payloadJson;
        CorrelationId = correlationId;
        IdempotencyKey = idempotencyKey;
        Actor = actor;
        Status = DeliveryStatus.Pending;
        NextAttemptAtUtc = now;
        CreatedAtUtc = now;
    }

    public NotificationChannel Channel { get; private set; }
    public NotificationPurpose Purpose { get; private set; }
    public Guid? UserId { get; private set; }
    public Guid? SubscriptionId { get; private set; }
    public string Destination { get; private set; } = string.Empty;
    public string PayloadJson { get; private set; } = "{}";
    public string? CorrelationId { get; private set; }
    public string IdempotencyKey { get; private set; } = string.Empty;
    public string? Actor { get; private set; }
    public string Provider { get; private set; } = string.Empty;
    public string ExternalId { get; private set; } = string.Empty;
    public string ErrorCode { get; private set; } = string.Empty;
    public DeliveryStatus Status { get; private set; }
    public int AttemptCount { get; private set; }
    public DateTime? AttemptedAtUtc { get; private set; }
    public DateTime? NextAttemptAtUtc { get; private set; }
    public DateTime? ClaimedUntilUtc { get; private set; }
    public string? LastError { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }

    public static Result<Delivery> Create(
        NotificationChannel channel,
        Guid? userId,
        Guid? subscriptionId,
        string destination,
        string payloadJson,
        string? correlationId,
        string idempotencyKey,
        DateTime now,
        NotificationPurpose purpose = NotificationPurpose.Marketing,
        string? actor = null)
    {
        Result<string> canonical = channel switch
        {
            NotificationChannel.Sms => RecipientCanonical.Mobile(destination),
            NotificationChannel.Email => RecipientCanonical.Email(destination),
            _ => string.IsNullOrWhiteSpace(destination)
                ? Result.Failure<string>(NotificationErrors.InvalidPayload)
                : destination.Trim()
        };
        if (canonical.IsFailure)
        {
            return Result.Failure<Delivery>(canonical.Error);
        }

        string normalizedKey = (idempotencyKey ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(payloadJson)
            || payloadJson.Length > 8000
            || normalizedKey.Length is 0 or > DeliveryKeys.MaxLength)
        {
            return Result.Failure<Delivery>(NotificationErrors.InvalidPayload);
        }

        if (channel == NotificationChannel.Push)
        {
            Result<Uri> endpoint = PushEndpointPolicy.Validate(canonical.Value);
            if (endpoint.IsFailure)
            {
                return Result.Failure<Delivery>(endpoint.Error);
            }

            Result payload = ValidatePushPayload(payloadJson);
            if (payload.IsFailure)
            {
                return Result.Failure<Delivery>(payload.Error);
            }
        }

        string? normalizedActor = string.IsNullOrWhiteSpace(actor)
            ? null
            : actor.Trim()[..Math.Min(actor.Trim().Length, 160)];

        string? normalizedCorrelationId = string.IsNullOrWhiteSpace(correlationId)
            ? null
            : correlationId.Trim();

        return new Delivery(
            Guid.NewGuid(),
            channel,
            purpose,
            userId,
            subscriptionId,
            canonical.Value,
            payloadJson,
            normalizedCorrelationId,
            normalizedKey,
            normalizedActor,
            now);
    }

    public Result Claim(DateTime now)
    {
        if (Status is DeliveryStatus.Sent or DeliveryStatus.Failed)
        {
            return Result.Failure(NotificationErrors.InvalidPayload);
        }

        if (Status == DeliveryStatus.Sending)
        {
            return Result.Success();
        }

        Status = DeliveryStatus.Sending;
        AttemptCount++;
        AttemptedAtUtc = now;
        ClaimedUntilUtc = now.AddMinutes(10);
        return Result.Success();
    }

    public void Apply(ProviderOutcome outcome, DateTime now, string? error, string? provider = null, string? externalId = null)
    {
        LastError = TruncateLastError(error);
        if (!string.IsNullOrWhiteSpace(provider))
        {
            Provider = provider.Trim()[..Math.Min(provider.Trim().Length, 64)];
        }

        if (!string.IsNullOrWhiteSpace(externalId))
        {
            ExternalId = externalId.Trim()[..Math.Min(externalId.Trim().Length, 128)];
        }

        ErrorCode = outcome.ToString();
        if (outcome == ProviderOutcome.Sent)
        {
            Status = DeliveryStatus.Sent;
            NextAttemptAtUtc = null;
            ClaimedUntilUtc = null;
            return;
        }

        if (outcome is ProviderOutcome.Failed or ProviderOutcome.Gone || AttemptCount >= MaxAttempts)
        {
            Status = DeliveryStatus.Failed;
            NextAttemptAtUtc = null;
            ClaimedUntilUtc = null;
            return;
        }

        Status = DeliveryStatus.Pending;
        ClaimedUntilUtc = null;
        int seconds = Math.Min(15 * 60, 60 * (int)Math.Pow(2, Math.Max(0, AttemptCount - 1)));
        NextAttemptAtUtc = now.AddSeconds(seconds);
    }

    private static string? TruncateLastError(string? error)
    {
        if (string.IsNullOrWhiteSpace(error))
        {
            return null;
        }

        string trimmed = error.Trim();
        return trimmed.Length <= MaxLastErrorLength ? trimmed : trimmed[..MaxLastErrorLength];
    }

    public static string MaskDestination(string destination)
    {
        string value = destination ?? string.Empty;
        if (value.Length <= 4)
        {
            return "****";
        }

        return $"{value[..2]}****{value[^2..]}";
    }

    private static Result ValidatePushPayload(string payloadJson)
    {
        Result size = PushPayloadPolicy.ValidateUtf8Size(payloadJson);
        if (size.IsFailure)
        {
            return size;
        }

        PushKeys? keys;
        try
        {
            keys = JsonSerializer.Deserialize<PushKeys>(payloadJson, PushJson);
        }
        catch (JsonException)
        {
            return Result.Failure(NotificationErrors.InvalidPayload);
        }

        if (keys is null)
        {
            return Result.Failure(NotificationErrors.InvalidPayload);
        }

        Result click = PushPayloadPolicy.ValidateLocalPath(string.IsNullOrWhiteSpace(keys.ClickPath) ? "/" : keys.ClickPath, false);
        if (click.IsFailure)
        {
            return click;
        }

        Result media = PushPayloadPolicy.ValidateLocalPath(keys.MediaPath, true);
        if (media.IsFailure)
        {
            return media;
        }

        return PushPayloadPolicy.ValidateSubscriptionKeys(keys.P256dh, keys.Auth);
    }

    private sealed record PushKeys(string? ClickPath, string? MediaPath, string P256dh, string Auth);
}
