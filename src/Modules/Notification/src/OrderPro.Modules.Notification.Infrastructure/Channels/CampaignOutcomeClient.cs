using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OrderPro.Modules.MarketingIntel.PublicApi.Deliveries;
using OrderPro.Modules.Notification.Application.Abstractions.Channels;
using OrderPro.Modules.Notification.Domain.Deliveries;

namespace OrderPro.Modules.Notification.Infrastructure.Channels;

internal sealed class CampaignOutcomeClient(
    IServiceScopeFactory scopes, IOptions<MarketingGateOptions> options, ILogger<CampaignOutcomeClient> logger)
    : ICampaignOutcomeClient
{
    public async Task NotifyAsync(Delivery delivery, CancellationToken cancellationToken = default)
    {
        string externalId = string.IsNullOrWhiteSpace(delivery.CorrelationId) ? delivery.ExternalId : delivery.CorrelationId;
        if (!options.Value.IsConfigured || string.IsNullOrWhiteSpace(externalId))
        {
            return;
        }

        DeliveryOutcome outcome = delivery.Status switch
        {
            DeliveryStatus.Sent => DeliveryOutcome.Sent,
            DeliveryStatus.Failed => DeliveryOutcome.Failed,
            _ => DeliveryOutcome.Queued
        };

        try
        {
            // Keep each callback's persistence scope independent, as with the former HTTP request.
            await using AsyncServiceScope scope = scopes.CreateAsyncScope();
            IMarketingDeliveryApi api = scope.ServiceProvider.GetRequiredService<IMarketingDeliveryApi>();
            _ = await api.RecordOutcomeAsync(
                options.Value.InternalApiKey, externalId, outcome, delivery.Provider, delivery.ErrorCode, cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(exception, "Campaign delivery callback failed");
        }
    }
}
