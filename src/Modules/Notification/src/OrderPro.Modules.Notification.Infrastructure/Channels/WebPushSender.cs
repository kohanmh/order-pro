using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using Lib.Net.Http.WebPush;
using Lib.Net.Http.WebPush.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Notification.Application.Abstractions.Channels;
using OrderPro.Modules.Notification.Domain.Deliveries;
using WebPushSubscription = Lib.Net.Http.WebPush.PushSubscription;

namespace OrderPro.Modules.Notification.Infrastructure.Channels;

internal sealed class WebPushSender(
    IHttpClientFactory httpClientFactory,
    IOptions<VapidOptions> options,
    ILogger<WebPushSender> logger) : IChannelSender
{
    public NotificationChannel Channel => NotificationChannel.Push;

    public async Task<ProviderOutcome> SendAsync(Delivery delivery, CancellationToken cancellationToken = default)
    {
        Result<Uri> endpoint = await ResolveEndpointAsync(delivery.Destination, cancellationToken);
        if (endpoint.IsFailure)
        {
            return ProviderOutcome.Gone;
        }

        PushPayloadParts? payload = JsonSerializer.Deserialize<PushPayloadParts>(delivery.PayloadJson);
        if (payload is null || string.IsNullOrWhiteSpace(options.Value.PublicKey) || string.IsNullOrWhiteSpace(options.Value.PrivateKey))
        {
            return ProviderOutcome.Failed;
        }

        var subscription = new WebPushSubscription
        {
            Endpoint = endpoint.Value.AbsoluteUri,
            Keys =
            {
                ["p256dh"] = payload.P256dh,
                ["auth"] = payload.Auth
            }
        };

        var client = new PushServiceClient(httpClientFactory.CreateClient("Notification.WebPush"))
        {
            DefaultAuthentication = new VapidAuthentication(options.Value.PublicKey, options.Value.PrivateKey)
            {
                Subject = string.IsNullOrWhiteSpace(options.Value.Subject) ? "mailto:noreply@localhost" : options.Value.Subject
            }
        };

        string json = JsonSerializer.Serialize(new
        {
            title = payload.Title,
            body = payload.Body,
            data = new { url = payload.ClickPath },
            image = payload.MediaPath
        });

        try
        {
            await client.RequestPushMessageDeliveryAsync(
                subscription,
                new PushMessage(json) { TimeToLive = 86400 },
                cancellationToken);
            return ProviderOutcome.Sent;
        }
        catch (PushServiceClientException exception) when (exception.StatusCode is System.Net.HttpStatusCode.NotFound or System.Net.HttpStatusCode.Gone)
        {
            return ProviderOutcome.Gone;
        }
        catch (PushServiceClientException exception) when ((int)exception.StatusCode is 408 or 425 or 429 or >= 500)
        {
            logger.LogWarning(exception, "Web push retryable failure {Status}", exception.StatusCode);
            return ProviderOutcome.Retry;
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Web push failed");
            return ProviderOutcome.Failed;
        }
    }

    private static async Task<Result<Uri>> ResolveEndpointAsync(string destination, CancellationToken cancellationToken)
    {
        Result<Uri> parsed = PushEndpointPolicy.Validate(destination);
        if (parsed.IsFailure)
        {
            return parsed;
        }

        try
        {
            IPAddress[] addresses = await Dns.GetHostAddressesAsync(parsed.Value.DnsSafeHost, cancellationToken);
            return PushEndpointPolicy.ValidateResolved(parsed.Value, addresses);
        }
        catch (SocketException)
        {
            return Result.Failure<Uri>(NotificationErrors.InvalidPayload);
        }
    }
}

internal sealed class ConfiguredVapidPublicKey(IOptions<VapidOptions> options) : IVapidPublicKey
{
    public string Value => options.Value.PublicKey;
}

internal sealed class VapidOptions
{
    public const string SectionName = "Notification:Vapid";

    public string Subject { get; init; } = string.Empty;
    public string PublicKey { get; init; } = string.Empty;
    public string PrivateKey { get; init; } = string.Empty;
}

internal sealed record PushPayloadParts(
    string Title,
    string Body,
    string? ClickPath,
    string? MediaPath,
    string P256dh,
    string Auth);
