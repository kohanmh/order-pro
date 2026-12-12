using OrderPro.Modules.Identity.Domain.Otps;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Abstractions.Otps;
using OrderPro.Modules.Identity.Application.Abstractions.Settings;

namespace OrderPro.Modules.Identity.Infrastructure.Otps;

internal sealed class NotificationOtpSender(
    HttpClient httpClient,
    IOtpSettings otpSettings,
    ILogger<NotificationOtpSender> logger) : IOtpSmsSender
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<Result> SendAsync(
        IReadOnlyCollection<string> mobiles,
        string code,
        string idempotencyKey,
        CancellationToken cancellationToken)
    {
        if (httpClient.BaseAddress is null || string.IsNullOrWhiteSpace(otpSettings.Current.NotificationInternalApiKey))
        {
            logger.LogError(
                "OTP SMS unavailable: Notification base address or internal API key is not configured. IdempotencyKey={IdempotencyKey}",
                idempotencyKey);
            return Result.Failure(OtpErrors.SmsUnavailable);
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, "v1/notification/internal/otp");

        request.Headers.TryAddWithoutValidation("X-Internal-Key", otpSettings.Current.NotificationInternalApiKey);

        request.Content = JsonContent.Create(new { mobiles, code, idempotencyKey }, options: Json);

        try
        {
            using HttpResponseMessage response = await httpClient.SendAsync(request, cancellationToken);
            if (response.IsSuccessStatusCode)
            {
                return Result.Success();
            }

            logger.LogError(
                "OTP SMS enqueue failed: HTTP {StatusCode}. IdempotencyKey={IdempotencyKey}",
                (int)response.StatusCode,
                idempotencyKey);
            return Result.Failure(OtpErrors.SmsUnavailable);
        }
        catch (HttpRequestException exception)
        {
            logger.LogError(
                exception,
                "OTP SMS enqueue failed: network error. IdempotencyKey={IdempotencyKey}",
                idempotencyKey);
            return Result.Failure(OtpErrors.SmsUnavailable);
        }
        catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogError(
                exception,
                "OTP SMS enqueue failed: timeout. IdempotencyKey={IdempotencyKey}",
                idempotencyKey);
            return Result.Failure(OtpErrors.SmsUnavailable);
        }
    }
}
