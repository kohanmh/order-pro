using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OrderPro.Modules.Notification.Application.Abstractions.Channels;
using OrderPro.Modules.Notification.Domain.Deliveries;

namespace OrderPro.Modules.Notification.Infrastructure.Channels;

internal sealed class FavaSmsSender(
    IHttpClientFactory httpClientFactory,
    IOptions<SmsOptions> smsOptions,
    IOptions<FavaSmsOptions> options,
    ILogger<FavaSmsSender> logger) : ISmsProviderSender
{
    private static readonly JsonSerializerOptions RequestJson = new();
    private static readonly JsonSerializerOptions ResponseJson = new(JsonSerializerDefaults.Web)
    {
        NumberHandling = JsonNumberHandling.AllowReadingFromString
    };

    public NotificationChannel Channel => NotificationChannel.Sms;
    public string Provider => "fava";

    public async Task<ChannelSendResult> SendAsync(Delivery delivery, CancellationToken cancellationToken = default)
    {
        using IDisposable? scope = logger.BeginScope(new Dictionary<string, object>
        {
            ["DeliveryId"] = delivery.Id,
            ["IdempotencyKey"] = delivery.IdempotencyKey,
            ["AttemptCount"] = delivery.AttemptCount,
            ["ProviderRequestId"] = Guid.NewGuid()
        });
        FavaSmsOptions settings = options.Value;
        if (!smsOptions.Value.Enabled || string.IsNullOrWhiteSpace(settings.ApiKey)
            || string.IsNullOrWhiteSpace(settings.SourceNumber)
            || !Uri.TryCreate(settings.SendUrl, UriKind.Absolute, out Uri? endpoint)
            || endpoint.Scheme != Uri.UriSchemeHttps)
        {
            return new ChannelSendResult(ProviderOutcome.Failed, "fava-unconfigured");
        }

        SmsBody? payload;
        try
        {
            payload = JsonSerializer.Deserialize<SmsBody>(delivery.PayloadJson, ResponseJson);
        }
        catch (JsonException)
        {
            return new ChannelSendResult(ProviderOutcome.Failed, "invalid-payload");
        }
        if (payload is null || string.IsNullOrWhiteSpace(payload.Message))
        {
            return new ChannelSendResult(ProviderOutcome.Failed, "invalid-payload");
        }

        bool otp = string.Equals(payload.Kind, nameof(SmsKind.Otp), StringComparison.OrdinalIgnoreCase)
            || !string.IsNullOrWhiteSpace(payload.Code) && payload.Code == payload.Message;
        if (otp && !settings.OtpMessageTemplate.Contains("{code}", StringComparison.Ordinal))
        {
            return new ChannelSendResult(ProviderOutcome.Failed, "fava-otp-template-invalid");
        }
        string code = string.IsNullOrWhiteSpace(payload.Code) ? payload.Message : payload.Code;
        string message = otp
            ? settings.OtpMessageTemplate.Replace("{code}", code, StringComparison.Ordinal)
            : payload.Message;
        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint);
        request.Headers.Add("X-API-KEY", settings.ApiKey);
        request.Content = JsonContent.Create(new FavaRequest(message, [delivery.Destination],
            delivery.Id.ToString("N"), settings.SourceNumber), options: RequestJson);
        var elapsed = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation("Fava SMS HTTP request started ProviderHost={ProviderHost} ProviderPath={ProviderPath} IsOtp={IsOtp}",
                    endpoint.Host, endpoint.AbsolutePath, otp);
            }
            HttpClient client = httpClientFactory.CreateClient("Notification.Fava");
            using HttpResponseMessage response = await client.SendAsync(request, cancellationToken);
            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation("Fava SMS HTTP response received HttpStatus={HttpStatus} ElapsedMs={ElapsedMs}",
                    (int)response.StatusCode, elapsed.ElapsedMilliseconds);
            }
            if (!response.IsSuccessStatusCode)
            {
                bool transient = (int)response.StatusCode is 408 or 425 or 429 or >= 500;
                return new ChannelSendResult(transient && !otp ? ProviderOutcome.Retry : ProviderOutcome.Failed,
                    $"fava-http-{(int)response.StatusCode}");
            }
            FavaResponse? body = await response.Content.ReadFromJsonAsync<FavaResponse>(ResponseJson, cancellationToken);
            FavaResultItem? receipt = body?.Result is { Length: 1 } ? body.Result[0] : null;
            bool accepted = body?.Status == true && body.StatusCode == 0
                && receipt is { Status: 0, MessageId: > 0 }
                && RecipientCanonical.Mobile(receipt.DestinationNumber).IsSuccess
                && RecipientCanonical.Mobile(receipt.DestinationNumber).Value == delivery.Destination;
            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation("Fava SMS result ProviderAccepted={ProviderAccepted} ProviderStatusCode={ProviderStatusCode} ItemStatus={ItemStatus} ProviderMessageId={ProviderMessageId}",
                    accepted, body?.StatusCode, receipt?.Status, receipt?.MessageId);
            }
            return accepted
                ? new ChannelSendResult(ProviderOutcome.Sent)
                : new ChannelSendResult(ProviderOutcome.Failed,
                    $"fava-rejected: status-{body?.StatusCode}; item-{receipt?.Status}");
        }
        catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            LogTransportFailure(exception);
            return new ChannelSendResult(otp ? ProviderOutcome.Failed : ProviderOutcome.Retry, "timeout");
        }
        catch (HttpRequestException exception)
        {
            LogTransportFailure(exception);
            return new ChannelSendResult(otp ? ProviderOutcome.Failed : ProviderOutcome.Retry, "fava-network-error");
        }
        catch (JsonException exception)
        {
            LogTransportFailure(exception);
            return new ChannelSendResult(ProviderOutcome.Failed, "fava-response-unknown");
        }
    }

    private void LogTransportFailure(Exception exception)
    {
        if (logger.IsEnabled(LogLevel.Warning))
        {
            logger.LogWarning("Fava SMS transport failure ExceptionType={ExceptionType}; provider acceptance is unknown",
                exception.GetType().FullName);
        }
    }

    private sealed record SmsBody(string Kind, string Message, string? Code);
    private sealed record FavaRequest(string Message, string[] DestinationNumbers, string UserTag, string SourceNumber);
    private sealed record FavaResponse(bool? Status, int? StatusCode, FavaResultItem?[]? Result);
    private sealed record FavaResultItem(string? DestinationNumber, long? MessageId, int? Status);
}
