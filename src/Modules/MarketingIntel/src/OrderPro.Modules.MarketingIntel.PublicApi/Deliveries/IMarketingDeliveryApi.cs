using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.MarketingIntel.PublicApi.Deliveries;

public interface IMarketingDeliveryApi
{
    Task<Result<DeliveryGate>> EvaluateAsync(
        string internalKey, Guid? userId, string? destination, DeliveryChannel channel, CancellationToken cancellationToken);

    Task<Result> RecordOutcomeAsync(
        string internalKey, string externalId, DeliveryOutcome outcome, string? provider, string? errorCode,
        CancellationToken cancellationToken);
}

public sealed record DeliveryGate(bool Allowed, string Reason);

public enum DeliveryChannel { Push = 1, Sms = 2, Email = 3 }
public enum DeliveryOutcome { Queued = 1, Sent = 2, Failed = 3 }
