using System.Text.Json;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Application.Abstractions.Http;
using OrderPro.Modules.Assistant.Application.Abstractions.Safety;

namespace OrderPro.Modules.Assistant.Infrastructure.Safety;

internal sealed class HttpAssistantOutbound(IAssistantHttpGateway http) : IAssistantOutbound
{
    public Task<Result> NotifyOrderPlacedAsync(Guid userId, string ordersText, string bearer, CancellationToken cancellationToken)
    {
        string message = $"سفارش شما در سیمرغ ثبت شد: {ordersText}. جزئیات را در پنل ببینید.";
        return NotifyAsync("ثبت سفارش", message, "/orders/", bearer, cancellationToken);
    }

    public Task<Result> NotifyVisitFollowupAsync(Guid userId, string templateKey, string bearer, CancellationToken cancellationToken)
    {
        string message = string.Equals(templateKey, "offer_ready", StringComparison.OrdinalIgnoreCase)
            ? "پیشنهاد فروش جدید برای فروشگاه شما آماده است. در دستیار فروش ببینید."
            : "ویزیت هوشمند فروشگاه شما تکمیل شد. برای ادامه خرید وارد سیمرغ شوید.";
        return NotifyAsync("ویزیت سیمرغ", message, "/assistant/", bearer, cancellationToken);
    }

    private async Task<Result> NotifyAsync(
        string title,
        string message,
        string clickPath,
        string bearer,
        CancellationToken cancellationToken)
    {
        string idempotency = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(title + "|" + message + "|" + clickPath)))[..32];
        Result<string> result = await http.SendAsync(
            "Assistant.Notification",
            "POST",
            "v1/notification/self-followup",
            bearer,
            JsonSerializer.Serialize(new
            {
                title,
                message,
                clickPath,
                correlationId = idempotency,
                idempotencyKey = idempotency
            }),
            cancellationToken);
        if (result.IsFailure)
        {
            return Result.Failure(result.Error);
        }

        return Result.Success();
    }
}
