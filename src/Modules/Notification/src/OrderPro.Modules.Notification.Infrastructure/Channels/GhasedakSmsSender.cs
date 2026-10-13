using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OrderPro.Modules.Notification.Application.Abstractions.Channels;
using OrderPro.Modules.Notification.Domain.Deliveries;

namespace OrderPro.Modules.Notification.Infrastructure.Channels;

internal sealed class GhasedakSmsSender(
    IHttpClientFactory httpClientFactory,
    IOptions<SmsOptions> options,
    ILogger<GhasedakSmsSender> logger) : IChannelSender
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public NotificationChannel Channel => NotificationChannel.Sms;

    public async Task<ProviderOutcome> SendAsync(Delivery delivery, CancellationToken cancellationToken = default)
    {
        SmsOptions settings = options.Value;
        if (!settings.Enabled || string.IsNullOrWhiteSpace(settings.ApiKey))
        {
            logger.LogInformation("SMS delivery is disabled or unconfigured");
            return ProviderOutcome.Failed;
        }

        SmsBody? payload = JsonSerializer.Deserialize<SmsBody>(delivery.PayloadJson, Json);
        if (payload is null)
        {
            return ProviderOutcome.Failed;
        }

        bool otp = string.Equals(payload.Kind, nameof(SmsKind.Otp), StringComparison.OrdinalIgnoreCase);
        using HttpRequestMessage request = otp ? Verify(settings, delivery.Destination, payload) : Simple(settings, delivery.Destination, payload);
        HttpClient client = httpClientFactory.CreateClient("Notification.Ghasedak");
        try
        {
            using HttpResponseMessage response = await client.SendAsync(request, cancellationToken);
            int status = (int)response.StatusCode;
            if (status is 408 or 425 or 429 or >= 500)
            {
                return ProviderOutcome.Retry;
            }

            bool? body = await GhasedakOutcome.InterpretAsync(response, cancellationToken);
            bool ok = body ?? response.IsSuccessStatusCode;
            return ok ? ProviderOutcome.Sent : ProviderOutcome.Failed;
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return ProviderOutcome.Retry;
        }
        catch (HttpRequestException exception)
        {
            logger.LogWarning(exception, "Ghasedak request failed");
            return ProviderOutcome.Retry;
        }
    }

    private static HttpRequestMessage Verify(SmsOptions settings, string mobile, SmsBody payload)
    {
        var request = new HttpRequestMessage(
            HttpMethod.Post,
            string.IsNullOrWhiteSpace(settings.VerifyUrl)
                ? "https://api.ghasedaksms.com/v2/send/verify"
                : settings.VerifyUrl);
        request.Headers.TryAddWithoutValidation("apikey", settings.ApiKey);
        request.Content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["receptor"] = mobile,
            ["type"] = "1",
            ["template"] = string.IsNullOrWhiteSpace(settings.Template) ? "simorghotp" : settings.Template,
            ["param1"] = payload.Code ?? payload.Message
        });
        return request;
    }

    private static HttpRequestMessage Simple(SmsOptions settings, string mobile, SmsBody payload)
    {
        var request = new HttpRequestMessage(
            HttpMethod.Post,
            string.IsNullOrWhiteSpace(settings.SendUrl)
                ? "https://api.ghasedaksms.com/v2/send/simple"
                : settings.SendUrl);
        request.Headers.TryAddWithoutValidation("apikey", settings.ApiKey);
        var fields = new Dictionary<string, string>
        {
            ["receptor"] = mobile,
            ["message"] = payload.Message
        };
        if (!string.IsNullOrWhiteSpace(settings.LineNumber))
        {
            fields["linenumber"] = settings.LineNumber;
        }

        request.Content = new FormUrlEncodedContent(fields);
        return request;
    }

    private sealed record SmsBody(string Kind, string Message, string? Code);
}

internal static class GhasedakOutcome
{
    public static async Task<bool?> InterpretAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        JsonElement payload;
        try
        {
            payload = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
        }
        catch (Exception)
        {
            return null;
        }

        if (payload.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        foreach (string key in new[] { "isSuccess", "IsSuccess", "success" })
        {
            if (payload.TryGetProperty(key, out JsonElement flag) && flag.ValueKind is JsonValueKind.True or JsonValueKind.False)
            {
                return flag.GetBoolean();
            }
        }

        foreach (string key in new[] { "statusCode", "StatusCode", "code" })
        {
            if (payload.TryGetProperty(key, out JsonElement code) && code.TryGetInt32(out int value))
            {
                return value is >= 200 and < 300;
            }
        }

        if (payload.TryGetProperty("return", out JsonElement nested)
            && nested.ValueKind == JsonValueKind.Object
            && nested.TryGetProperty("status", out JsonElement status)
            && status.TryGetInt32(out int kavenegar))
        {
            return kavenegar == 200;
        }

        return null;
    }
}

internal sealed class SmsOptions
{
    public const string SectionName = "Notification:Sms";

    public bool Enabled { get; init; }
    public string Provider { get; init; } = "ghasedak";
    public string ApiKey { get; init; } = string.Empty;
    public string VerifyUrl { get; init; } = string.Empty;
    public string SendUrl { get; init; } = string.Empty;
    public string Template { get; init; } = "simorghotp";
    public string LineNumber { get; init; } = string.Empty;
}
