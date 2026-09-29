using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Notification.Domain.Deliveries;

public sealed class Delivery : Entity
{
    public const int MaxAttempts = 3;

    private Delivery()
    {
    }

    public Guid Id { get; private set; }
    public NotificationChannel Channel { get; private set; }
    public Guid? UserId { get; private set; }
    public Guid? SubscriptionId { get; private set; }
    public string Destination { get; private set; } = string.Empty;
    public string PayloadJson { get; private set; } = "{}";
    public string? CorrelationId { get; private set; }
    public string IdempotencyKey { get; private set; } = string.Empty;
    public DeliveryStatus Status { get; private set; }
    public int AttemptCount { get; private set; }
    public DateTime? AttemptedAtUtc { get; private set; }
    public DateTime? NextAttemptAtUtc { get; private set; }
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
        DateTime now)
    {
        string normalizedDestination = (destination ?? string.Empty).Trim();
        string normalizedKey = (idempotencyKey ?? string.Empty).Trim();
        if (normalizedDestination.Length is 0 or > 500
            || string.IsNullOrWhiteSpace(payloadJson)
            || payloadJson.Length > 8000
            || normalizedKey.Length is 0 or > 160)
        {
            return Result.Failure<Delivery>(NotificationErrors.InvalidPayload);
        }

        if (channel == NotificationChannel.Push)
        {
            Result<Uri> endpoint = PushEndpointPolicy.Validate(normalizedDestination);
            if (endpoint.IsFailure)
            {
                return Result.Failure<Delivery>(endpoint.Error);
            }
        }

        return new Delivery
        {
            Id = Guid.NewGuid(),
            Channel = channel,
            UserId = userId,
            SubscriptionId = subscriptionId,
            Destination = normalizedDestination,
            PayloadJson = payloadJson,
            CorrelationId = string.IsNullOrWhiteSpace(correlationId) ? null : correlationId.Trim(),
            IdempotencyKey = normalizedKey,
            Status = DeliveryStatus.Pending,
            NextAttemptAtUtc = now,
            CreatedAtUtc = now
        };
    }

    public Result Claim(DateTime now)
    {
        if (Status is DeliveryStatus.Sent or DeliveryStatus.Failed)
        {
            return Result.Failure(NotificationErrors.InvalidPayload);
        }

        Status = DeliveryStatus.Sending;
        AttemptCount++;
        AttemptedAtUtc = now;
        return Result.Success();
    }

    public void Apply(ProviderOutcome outcome, DateTime now, string? error)
    {
        LastError = string.IsNullOrWhiteSpace(error) ? null : error.Trim()[..Math.Min(error.Trim().Length, 200)];
        if (outcome == ProviderOutcome.Sent)
        {
            Status = DeliveryStatus.Sent;
            NextAttemptAtUtc = null;
            return;
        }

        if (outcome is ProviderOutcome.Failed or ProviderOutcome.Gone || AttemptCount >= MaxAttempts)
        {
            Status = DeliveryStatus.Failed;
            NextAttemptAtUtc = null;
            return;
        }

        Status = DeliveryStatus.Pending;
        int seconds = Math.Min(15 * 60, 60 * (int)Math.Pow(2, Math.Max(0, AttemptCount - 1)));
        NextAttemptAtUtc = now.AddSeconds(seconds);
    }
}
