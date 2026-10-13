using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OrderPro.Modules.Notification.Application.Abstractions.Channels;
using OrderPro.Modules.Notification.Domain.Deliveries;

namespace OrderPro.Modules.Notification.Infrastructure.Channels;

internal sealed class HttpCampaignOutcomeClient(
    HttpClient http,
    IOptions<MarketingGateOptions> options,
    ILogger<HttpCampaignOutcomeClient> logger) : ICampaignOutcomeClient
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task NotifyAsync(Delivery delivery, CancellationToken cancellationToken = default)
    {
        string externalId = string.IsNullOrWhiteSpace(delivery.CorrelationId)
            ? delivery.ExternalId
            : delivery.CorrelationId;
        if (string.IsNullOrWhiteSpace(options.Value.BaseUrl)
            || string.IsNullOrWhiteSpace(options.Value.InternalApiKey)
            || string.IsNullOrWhiteSpace(externalId))
        {
            return;
        }

        string status = delivery.Status switch
        {
            DeliveryStatus.Sent => "Sent",
            DeliveryStatus.Failed => "Failed",
            _ => "Queued"
        };

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "v1/marketing-intel/internal/delivery-callback");
            request.Headers.TryAddWithoutValidation("X-Internal-Key", options.Value.InternalApiKey);
            request.Content = JsonContent.Create(
                new
                {
                    externalId,
                    status,
                    provider = delivery.Provider,
                    errorCode = delivery.ErrorCode
                },
                options: Json);
            using HttpResponseMessage response = await http.SendAsync(request, cancellationToken);
            _ = response.StatusCode;
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Campaign delivery callback failed");
        }
    }
}
