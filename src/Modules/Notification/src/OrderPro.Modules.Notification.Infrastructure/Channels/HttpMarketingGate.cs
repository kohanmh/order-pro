using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;
using OrderPro.Modules.Notification.Application.Abstractions.Channels;
using OrderPro.Modules.Notification.Domain.Deliveries;

namespace OrderPro.Modules.Notification.Infrastructure.Channels;

internal sealed class HttpMarketingGate(HttpClient http, IOptions<MarketingGateOptions> options) : IMarketingGate
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<MarketingDecision> EvaluateAsync(Delivery delivery, CancellationToken cancellationToken)
    {
        if (delivery.Purpose == NotificationPurpose.Transactional
            || delivery.Channel == NotificationChannel.Sms
                && delivery.PayloadJson.Contains("\"kind\":\"Otp\"", StringComparison.Ordinal))
        {
            return new MarketingDecision(true, false, "transactional");
        }

        MarketingGateOptions configured = options.Value;
        if (string.IsNullOrWhiteSpace(configured.BaseUrl) || string.IsNullOrWhiteSpace(configured.InternalApiKey))
        {
            // Fail closed: marketing/non-OTP traffic must not send when consent gate is unavailable.
            return new MarketingDecision(false, true, "unconfigured");
        }

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "v1/marketing-intel/internal/send-gate");
            request.Headers.TryAddWithoutValidation("X-Internal-Key", configured.InternalApiKey);
            request.Content = JsonContent.Create(
                new { userId = delivery.UserId, destination = delivery.Destination, channel = delivery.Channel.ToString() },
                options: Json);
            using HttpResponseMessage response = await http.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return new MarketingDecision(false, true, "gate-unavailable");
            }

            GateBody? body = await response.Content.ReadFromJsonAsync<GateBody>(Json, cancellationToken);
            return body is { Allowed: true }
                ? new MarketingDecision(true, false, "allowed")
                : new MarketingDecision(false, false, body?.Reason ?? "denied");
        }
        catch (HttpRequestException)
        {
            return new MarketingDecision(false, true, "gate-unavailable");
        }
    }

    private sealed record GateBody(bool Allowed, string? Reason);
}

internal sealed class MarketingGateOptions
{
    public const string SectionName = "Notification:MarketingIntel";

    public string BaseUrl { get; init; } = string.Empty;
    public string InternalApiKey { get; init; } = string.Empty;
}
