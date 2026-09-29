namespace OrderPro.Modules.MarketingIntel.Application.Abstractions.Webhooks;

public interface IOutboundWebhookDispatcher
{
    Task DispatchAsync(string eventName, string jsonPayload, CancellationToken cancellationToken);
}
