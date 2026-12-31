namespace OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;

/// <summary>Classifies a domain failure without changing the worker's ownership or exhaustion guarantees.</summary>
public sealed record DomainDeliveryFailure(bool Terminal, int RetryMilliseconds, string Error);
