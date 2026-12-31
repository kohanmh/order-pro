using Microsoft.Extensions.Options;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.PublicApi.Deliveries;
using OrderPro.Modules.Notification.Application.Abstractions.Channels;
using OrderPro.Modules.Notification.Domain.Deliveries;

namespace OrderPro.Modules.Notification.Infrastructure.Channels;

internal sealed class MarketingGate(IMarketingDeliveryApi api, IOptions<MarketingGateOptions> options) : IMarketingGate
{
    public async Task<MarketingDecision> EvaluateAsync(Delivery delivery, CancellationToken cancellationToken)
    {
        if (delivery.Purpose == NotificationPurpose.Transactional
            || delivery.Channel == NotificationChannel.Sms
                && delivery.PayloadJson.Contains("\"kind\":\"Otp\"", StringComparison.Ordinal))
        {
            return new MarketingDecision(true, false, "transactional");
        }

        MarketingGateOptions configured = options.Value;
        if (!configured.IsConfigured)
        {
            return new MarketingDecision(false, true, "unconfigured");
        }

        try
        {
            Result<DeliveryGate> result = await api.EvaluateAsync(
                configured.InternalApiKey, delivery.UserId, delivery.Destination, (DeliveryChannel)delivery.Channel, cancellationToken);
            if (result.IsFailure)
            {
                return new MarketingDecision(false, true, "gate-unavailable");
            }

            return result.Value.Allowed
                ? new MarketingDecision(true, false, "allowed")
                : new MarketingDecision(false, false, result.Value.Reason);
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            return new MarketingDecision(false, true, "gate-unavailable");
        }
    }
}

internal sealed class MarketingGateOptions
{
    public const string SectionName = "Notification:MarketingIntel";

    // Retain the legacy opt-in condition during migration. The URL is never used for transport.
    public string BaseUrl { get; init; } = string.Empty;
    public string InternalApiKey { get; init; } = string.Empty;
    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(InternalApiKey)
        && Uri.TryCreate(BaseUrl, UriKind.Absolute, out Uri? uri)
        && uri.Scheme is "http" or "https"
        && !string.IsNullOrWhiteSpace(uri.Host);
}
