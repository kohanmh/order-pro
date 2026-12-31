using System.Security.Cryptography;
using System.Text;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Application.Abstractions.Safety;
using OrderPro.Modules.Assistant.Domain;
using OrderPro.Modules.Assistant.Infrastructure.Http;
using OrderPro.Modules.Notification.PublicApi;

namespace OrderPro.Modules.Assistant.Infrastructure.Safety;

internal sealed class AssistantNotificationOutbound(INotificationSelfFollowupApi api) : IAssistantOutbound
{
    public Task<Result> NotifyOrderPlacedAsync(Guid userId, string ordersText, string bearer, CancellationToken cancellationToken)
    {
        string message = $"سفارش شما در سیمرغ ثبت شد: {ordersText}. جزئیات را در پنل ببینید.";
        return NotifyAsync(userId, "ثبت سفارش", message, "/orders/", bearer, cancellationToken);
    }

    public Task<Result> NotifyVisitFollowupAsync(Guid userId, string templateKey, string bearer, CancellationToken cancellationToken)
    {
        string message = string.Equals(templateKey, "offer_ready", StringComparison.OrdinalIgnoreCase)
            ? "پیشنهاد فروش جدید برای فروشگاه شما آماده است. در دستیار فروش ببینید."
            : "ویزیت هوشمند فروشگاه شما تکمیل شد. برای ادامه خرید وارد سیمرغ شوید.";
        return NotifyAsync(userId, "ویزیت سیمرغ", message, "/assistant/", bearer, cancellationToken);
    }

    private async Task<Result> NotifyAsync(
        Guid userId, string title, string message, string clickPath, string bearer, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(bearer))
        {
            return Result.Failure(AssistantHttpStatus.Map("Notification", 401));
        }

        string idempotency = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(title + "|" + message + "|" + clickPath)))[..32];
        try
        {
            Result<SelfFollowupCounts> result = await api.EnqueueAsync(
                userId, new SelfFollowup(title, message, clickPath, idempotency, idempotency), cancellationToken);
            return result.IsFailure ? Result.Failure(Map(result.Error)) : Result.Success();
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Result.Failure(AssistantErrors.ProviderTimeout);
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            return Result.Failure(AssistantErrors.DependencyUnavailable);
        }
    }

    private static Error Map(Error error) =>
        AssistantHttpStatus.Map("Notification", error.Type switch
        {
            ErrorType.Validation or ErrorType.Problem => 400,
            ErrorType.Unauthorized => 401,
            ErrorType.Forbidden => 403,
            ErrorType.NotFound => 404,
            ErrorType.Conflict => 409,
            _ => 500
        });
}
