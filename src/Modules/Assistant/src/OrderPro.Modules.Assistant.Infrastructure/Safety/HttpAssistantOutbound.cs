using System.Text.Json;
using OrderPro.Modules.Assistant.Application.Abstractions.Http;
using OrderPro.Modules.Assistant.Application.Abstractions.Safety;

namespace OrderPro.Modules.Assistant.Infrastructure.Safety;

internal sealed class HttpAssistantOutbound(IAssistantHttpGateway http) : IAssistantOutbound
{
    public Task NotifyOrderPlacedAsync(Guid userId, string ordersText, string bearer, CancellationToken cancellationToken)
    {
        string message = $"سفارش شما در سیمرغ ثبت شد: {ordersText}. جزئیات را در پنل ببینید.";
        return NotifyAsync(userId, "ثبت سفارش", message, "/orders/", bearer, cancellationToken);
    }

    public Task NotifyVisitFollowupAsync(Guid userId, string templateKey, string bearer, CancellationToken cancellationToken)
    {
        string message = string.Equals(templateKey, "offer_ready", StringComparison.OrdinalIgnoreCase)
            ? "پیشنهاد فروش جدید برای فروشگاه شما آماده است. در دستیار فروش ببینید."
            : "ویزیت هوشمند فروشگاه شما تکمیل شد. برای ادامه خرید وارد سیمرغ شوید.";
        return NotifyAsync(userId, "ویزیت سیمرغ", message, "/assistant/", bearer, cancellationToken);
    }

    private async Task NotifyAsync(
        Guid userId,
        string title,
        string message,
        string clickPath,
        string bearer,
        CancellationToken cancellationToken)
    {
        try
        {
            string idempotency = Guid.NewGuid().ToString("N");
            await http.SendAsync(
                "Assistant.Notification",
                "POST",
                "v1/notification/sms",
                bearer,
                JsonSerializer.Serialize(new
                {
                    userIds = new[] { userId },
                    message,
                    idempotencyKey = $"{idempotency}-sms",
                    purpose = 1
                }),
                cancellationToken);
            await http.SendAsync(
                "Assistant.Notification",
                "POST",
                "v1/notification/push",
                bearer,
                JsonSerializer.Serialize(new
                {
                    userIds = new[] { userId },
                    title,
                    body = message,
                    clickPath,
                    idempotencyKey = $"{idempotency}-push",
                    purpose = 1
                }),
                cancellationToken);
        }
        catch (Exception)
        {
            // Outbound must never break the turn.
        }
    }
}
