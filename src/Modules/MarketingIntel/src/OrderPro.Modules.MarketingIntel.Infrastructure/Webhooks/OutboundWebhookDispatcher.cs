using Microsoft.Extensions.Logging;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Webhooks;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.Webhooks;

internal sealed class OutboundWebhookDispatcher(
    IHttpClientFactory httpClientFactory,
    IMarketingIntelRepository store,
    ILogger<OutboundWebhookDispatcher> logger) : IOutboundWebhookDispatcher
{
    public async Task DispatchAsync(string eventName, string jsonPayload, CancellationToken cancellationToken)
    {
        IReadOnlyList<OutboundWebhook> webhooks = await store.ListActiveWebhooksAsync(cancellationToken);
        if (webhooks.Count == 0)
        {
            return;
        }

        HttpClient http = httpClientFactory.CreateClient("MarketingIntel.Webhooks");
        byte[] body = Encoding.UTF8.GetBytes(jsonPayload);
        foreach (OutboundWebhook webhook in webhooks)
        {
            if (!Subscribes(webhook.EventsJson, eventName) || !WebhookUrl.IsPublicHttps(webhook.Url))
            {
                continue;
            }

            string signature = Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(webhook.Secret), body))
                .ToLowerInvariant();
            using var request = new HttpRequestMessage(HttpMethod.Post, webhook.Url);
            request.Content = new ByteArrayContent(body);
            request.Content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/json");
            request.Headers.TryAddWithoutValidation("X-OrderPro-Event", eventName);
            request.Headers.TryAddWithoutValidation("X-OrderPro-Signature", signature);
            try
            {
                using HttpResponseMessage response = await http.SendAsync(request, cancellationToken);
                if ((int)response.StatusCode >= 400)
                {
                    logger.LogWarning("Webhook {WebhookId} returned {Status} for {Event}", webhook.Id, (int)response.StatusCode, eventName);
                }
            }
            catch (HttpRequestException exception)
            {
                logger.LogWarning(exception, "Webhook {WebhookId} failed for {Event}", webhook.Id, eventName);
            }
        }
    }

    private static bool Subscribes(string eventsJson, string eventName)
    {
        try
        {
            using var document = JsonDocument.Parse(string.IsNullOrWhiteSpace(eventsJson) ? "[]" : eventsJson);
            if (document.RootElement.ValueKind != JsonValueKind.Array)
            {
                return false;
            }

            foreach (JsonElement item in document.RootElement.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.String
                    && string.Equals(item.GetString(), eventName, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
        }
        catch (JsonException)
        {
            return false;
        }

        return false;
    }
}
