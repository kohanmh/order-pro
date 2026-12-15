using Microsoft.Extensions.Logging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Abstractions.Otps;
using OrderPro.Modules.Identity.Domain.Otps;
using OrderPro.Modules.Notification.PublicApi;

namespace OrderPro.Modules.Identity.Infrastructure.Otps;

internal sealed class NotificationOtpSender(
    INotificationApi notification,
    ILogger<NotificationOtpSender> logger) : IOtpSmsSender
{
    public async Task<Result> SendAsync(
        IReadOnlyCollection<string> mobiles,
        string code,
        string idempotencyKey,
        CancellationToken cancellationToken)
    {
        Result<int> result = await notification.EnqueueOtpAsync(mobiles, code, idempotencyKey, cancellationToken);
        if (result.IsSuccess)
        {
            return Result.Success();
        }
        logger.LogError("OTP enqueue failed ErrorCode={ErrorCode} IdempotencyKey={IdempotencyKey}",
            result.Error.Code, idempotencyKey);
        return Result.Failure(OtpErrors.SmsUnavailable);
    }
}
