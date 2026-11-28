using OrderPro.Modules.Identity.Domain.Otps;
using System.Net.Http.Json;
using System.Text.Json;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Abstractions.Otps;

namespace OrderPro.Modules.Identity.Infrastructure.Otps;

internal sealed class NotificationOtpSender(HttpClient httpClient, IOtpSettings otpSettings) : IOtpSmsSender
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<Result> SendAsync(string mobile, string code, string idempotencyKey, CancellationToken cancellationToken)
    {
        if (httpClient.BaseAddress is null || string.IsNullOrWhiteSpace(otpSettings.Current.NotificationInternalApiKey))
        {
            return Result.Failure(OtpErrors.SmsUnavailable);
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, "v1/notification/internal/otp");

        request.Headers.TryAddWithoutValidation("X-Internal-Key", otpSettings.Current.NotificationInternalApiKey);

        request.Content = JsonContent.Create(new { mobile, code, idempotencyKey }, options: Json);

        try
        {
            using HttpResponseMessage response = await httpClient.SendAsync(request, cancellationToken);
            return response.IsSuccessStatusCode
                ? Result.Success()
                : Result.Failure(OtpErrors.SmsUnavailable);
        }
        catch (HttpRequestException)
        {
            return Result.Failure(OtpErrors.SmsUnavailable);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Result.Failure(OtpErrors.SmsUnavailable);
        }
    }
}
