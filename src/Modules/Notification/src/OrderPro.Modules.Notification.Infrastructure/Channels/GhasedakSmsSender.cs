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
    ILogger<GhasedakSmsSender> logger) : ISmsProviderSender
{
    internal const string GatewayOtpUrl = "https://gateway.ghasedak.me/rest/api/v1/WebService/SendOtpWithParams";
    internal const string LegacyOtpUrl = "https://api.ghasedaksms.com/v2/send/verify";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public NotificationChannel Channel => NotificationChannel.Sms;
    public string Provider => "ghasedak";

    public async Task<ChannelSendResult> SendAsync(Delivery delivery, CancellationToken cancellationToken = default)
    {
        SmsOptions settings = options.Value;
        if (!settings.Enabled || string.IsNullOrWhiteSpace(settings.ApiKey))
        {
            logger.LogWarning("SMS delivery is disabled or unconfigured");
            return new ChannelSendResult(ProviderOutcome.Failed, "sms-unconfigured");
        }

        SmsBody? payload = JsonSerializer.Deserialize<SmsBody>(delivery.PayloadJson, Json);
        if (payload is null)
        {
            return new ChannelSendResult(ProviderOutcome.Failed, "invalid-payload");
        }

        bool otp = IsOtp(payload);
        try
        {
            return otp
                ? await SendOtpAsync(settings, delivery, payload, cancellationToken)
                : await DispatchAsync(Simple(settings, delivery.Destination, payload), cancellationToken);
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new ChannelSendResult(ProviderOutcome.Retry, "timeout");
        }
        catch (HttpRequestException exception)
        {
            logger.LogWarning(exception, "Ghasedak request failed");
            return new ChannelSendResult(
                ProviderOutcome.Retry,
                string.IsNullOrWhiteSpace(exception.Message) ? "network" : $"network: {exception.Message}");
        }
    }

    private async Task<ChannelSendResult> SendOtpAsync(
        SmsOptions settings,
        Delivery delivery,
        SmsBody payload,
        CancellationToken cancellationToken)
    {
        string code = string.IsNullOrWhiteSpace(payload.Code) ? payload.Message : payload.Code;
        ChannelSendResult modern = await DispatchAsync(GatewayVerify(settings, delivery, code), cancellationToken);
        if (modern.Outcome is ProviderOutcome.Sent or ProviderOutcome.Retry)
        {
            return modern;
        }

        ChannelSendResult legacy = await DispatchAsync(
            LegacyVerify(settings, delivery.Destination, code),
            cancellationToken);
        if (legacy.Outcome == ProviderOutcome.Failed)
        {
            return new ChannelSendResult(
                ProviderOutcome.Failed,
                CombineErrors("gateway", modern.Error, "legacy", legacy.Error));
        }

        return legacy;
    }

    private async Task<ChannelSendResult> DispatchAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        using (request)
        {
            HttpClient client = httpClientFactory.CreateClient("Notification.Ghasedak");
            using HttpResponseMessage response = await client.SendAsync(request, cancellationToken);
            int status = (int)response.StatusCode;
            string raw = await response.Content.ReadAsStringAsync(cancellationToken);
            GhasedakRead body = GhasedakOutcome.Read(raw, response.IsSuccessStatusCode);
            if (status is 408 or 425 or 429 or >= 500)
            {
                return new ChannelSendResult(ProviderOutcome.Retry, DescribeHttpError(status, body.Message, raw));
            }

            if (body.Success)
            {
                return new ChannelSendResult(ProviderOutcome.Sent);
            }

            logger.LogWarning(
                "Ghasedak rejected SMS http {Status} {Message}",
                status,
                body.Message);
            return new ChannelSendResult(ProviderOutcome.Failed, DescribeHttpError(status, body.Message, raw));
        }
    }

    private static string DescribeHttpError(int status, string? message, string raw)
    {
        if (!string.IsNullOrWhiteSpace(message))
        {
            return TruncateError($"http-{status}: {message}");
        }

        if (string.IsNullOrWhiteSpace(raw))
        {
            return $"http-{status}: empty-body";
        }

        // Provider sometimes returns an ASP.NET HTML 404 page; never persist the full document.
        string body = raw.Trim();
        if (body.Contains("<html", StringComparison.OrdinalIgnoreCase)
            || body.Contains("The resource cannot be found", StringComparison.OrdinalIgnoreCase))
        {
            return TruncateError($"http-{status}: provider-html-404");
        }

        return TruncateError($"http-{status}: {body}");
    }

    private static string CombineErrors(string firstLabel, string? first, string secondLabel, string? second)
    {
        string left = string.IsNullOrWhiteSpace(first) ? firstLabel : $"{firstLabel}: {first.Trim()}";
        string right = string.IsNullOrWhiteSpace(second) ? secondLabel : $"{secondLabel}: {second.Trim()}";
        return TruncateError($"{left}; {right}");
    }

    private static string TruncateError(string value)
    {
        string trimmed = value.Trim();
        return trimmed.Length <= Delivery.MaxLastErrorLength
            ? trimmed
            : trimmed[..Delivery.MaxLastErrorLength];
    }

    private static bool IsOtp(SmsBody payload) =>
        string.Equals(payload.Kind, nameof(SmsKind.Otp), StringComparison.OrdinalIgnoreCase)
        || !string.IsNullOrWhiteSpace(payload.Code) && payload.Code.Equals(payload.Message, StringComparison.Ordinal);

    private static bool IsLegacyVerifyUrl(string? url) =>
        !string.IsNullOrWhiteSpace(url)
        && url.Contains("/v2/send/verify", StringComparison.OrdinalIgnoreCase);

    private static HttpRequestMessage GatewayVerify(SmsOptions settings, Delivery delivery, string code)
    {
        string template = string.IsNullOrWhiteSpace(settings.Template) ? "simorghotp" : settings.Template;
        var request = new HttpRequestMessage(HttpMethod.Post, GatewayOtpUrl);
        request.Headers.TryAddWithoutValidation("ApiKey", settings.ApiKey);
        request.Content = JsonContent.Create(
            new
            {
                receptors = new[]
                {
                    new { mobile = delivery.Destination, clientReferenceId = delivery.Id.ToString("N") }
                },
                templateName = template,
                param1 = code,
                isVoice = false,
                udh = false
            },
            options: Json);
        return request;
    }

    private static HttpRequestMessage LegacyVerify(SmsOptions settings, string mobile, string code)
    {
        string url = string.IsNullOrWhiteSpace(settings.VerifyUrl) || !IsLegacyVerifyUrl(settings.VerifyUrl)
            ? LegacyOtpUrl
            : settings.VerifyUrl;
        var request = new HttpRequestMessage(HttpMethod.Post, url);
        request.Headers.TryAddWithoutValidation("apikey", settings.ApiKey);
        request.Content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["receptor"] = mobile,
            ["type"] = "1",
            ["template"] = string.IsNullOrWhiteSpace(settings.Template) ? "simorghotp" : settings.Template,
            ["param1"] = code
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

internal readonly record struct GhasedakRead(bool Success, string? Message);

internal static class GhasedakOutcome
{
    public static GhasedakRead Read(string? raw, bool httpSuccess)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return new GhasedakRead(httpSuccess, httpSuccess ? null : "empty-body");
        }

        JsonElement payload;
        try
        {
            payload = JsonSerializer.Deserialize<JsonElement>(raw);
        }
        catch (JsonException)
        {
            return new GhasedakRead(httpSuccess, Truncate(raw));
        }

        if (payload.ValueKind != JsonValueKind.Object)
        {
            return new GhasedakRead(httpSuccess, Truncate(raw));
        }

        string? message = FirstString(payload, "message", "Message");
        bool? flag = FirstBool(payload, "isSuccess", "IsSuccess", "success");
        if (flag is bool explicitFlag)
        {
            return new GhasedakRead(explicitFlag, message);
        }

        if (FirstInt(payload, "statusCode", "StatusCode", "statuscode") is int statusCode)
        {
            return new GhasedakRead(statusCode is >= 200 and < 300, message ?? $"status-{statusCode}");
        }

        if (TryProperty(payload, "return", out JsonElement nested)
            && nested.ValueKind == JsonValueKind.Object
            && FirstInt(nested, "status", "Status") is int kavenegar)
        {
            return new GhasedakRead(kavenegar == 200, message);
        }

        string? result = FirstString(payload, "result", "Result");
        if (string.Equals(result, "success", StringComparison.OrdinalIgnoreCase))
        {
            return new GhasedakRead(true, message);
        }

        if (string.Equals(result, "error", StringComparison.OrdinalIgnoreCase))
        {
            return new GhasedakRead(false, message ?? "error");
        }

        return new GhasedakRead(httpSuccess, message ?? Truncate(raw));
    }

    private static bool? FirstBool(JsonElement payload, params string[] names)
    {
        foreach (string name in names)
        {
            if (TryProperty(payload, name, out JsonElement value)
                && value.ValueKind is JsonValueKind.True or JsonValueKind.False)
            {
                return value.GetBoolean();
            }
        }

        return null;
    }

    private static int? FirstInt(JsonElement payload, params string[] names)
    {
        foreach (string name in names)
        {
            if (!TryProperty(payload, name, out JsonElement value))
            {
                continue;
            }

            if (value.TryGetInt32(out int number))
            {
                return number;
            }

            if (value.ValueKind == JsonValueKind.String
                && int.TryParse(value.GetString(), out int parsed))
            {
                return parsed;
            }
        }

        return null;
    }

    private static string? FirstString(JsonElement payload, params string[] names)
    {
        foreach (string name in names)
        {
            if (TryProperty(payload, name, out JsonElement value)
                && value.ValueKind == JsonValueKind.String)
            {
                string? text = value.GetString();
                if (!string.IsNullOrWhiteSpace(text))
                {
                    return Truncate(text);
                }
            }
        }

        return null;
    }

    private static bool TryProperty(JsonElement payload, string name, out JsonElement value)
    {
        foreach (JsonProperty property in payload.EnumerateObject())
        {
            if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                value = property.Value;
                return true;
            }
        }

        value = default;
        return false;
    }

    private static string Truncate(string value)
    {
        string trimmed = value.Trim();
        return trimmed.Length <= Delivery.MaxLastErrorLength ? trimmed : trimmed[..Delivery.MaxLastErrorLength];
    }
}

internal sealed class SmsOptions
{
    public const string SectionName = "Notification:Sms";

    public bool Enabled { get; set; }
    public string Provider { get; set; } = "ghasedak";
    public string ApiKey { get; set; } = string.Empty;
    public string VerifyUrl { get; set; } = GhasedakSmsSender.GatewayOtpUrl;
    public string SendUrl { get; set; } = string.Empty;
    public string Template { get; set; } = "simorghotp";
    public string LineNumber { get; set; } = string.Empty;
}
