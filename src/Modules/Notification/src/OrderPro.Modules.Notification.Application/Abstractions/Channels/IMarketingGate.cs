using OrderPro.Modules.Notification.Domain.Deliveries;

namespace OrderPro.Modules.Notification.Application.Abstractions.Channels;

public interface IMarketingGate
{
    Task<MarketingDecision> EvaluateAsync(Delivery delivery, CancellationToken cancellationToken);
}

public sealed record MarketingDecision(bool Allowed, bool Retry, string Reason);
