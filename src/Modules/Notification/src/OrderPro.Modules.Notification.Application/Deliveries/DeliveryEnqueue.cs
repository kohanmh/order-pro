using System.Text.Json;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Notification.Application.Abstractions.Data;
using OrderPro.Modules.Notification.Domain.Deliveries;

namespace OrderPro.Modules.Notification.Application.Deliveries;

internal static class DeliveryEnqueue
{
    public static async Task<Result<int>> SaveAsync(
        IDeliveryCommandRepository deliveries,
        IUnitOfWork unitOfWork,
        IReadOnlyList<Delivery> created,
        CancellationToken cancellationToken)
    {
        foreach (Delivery delivery in created)
        {
            Delivery? existing = await deliveries.GetByIdempotencyKeyAsync(delivery.IdempotencyKey, cancellationToken);
            if (existing is not null)
            {
                if (!string.Equals(existing.PayloadJson, delivery.PayloadJson, StringComparison.Ordinal)
                    || existing.Channel != delivery.Channel
                    || !string.Equals(existing.Destination, delivery.Destination, StringComparison.Ordinal))
                {
                    return Result.Failure<int>(NotificationErrors.IdempotencyConflict);
                }

                continue;
            }

            deliveries.Add(delivery);
        }

        Result saved = await unitOfWork.SaveAsync(NotificationErrors.IdempotencyConflict, cancellationToken);
        return saved.IsFailure ? Result.Failure<int>(saved.Error) : created.Count;
    }

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static string PushJson(PushPayloadParts parts) =>
        JsonSerializer.Serialize(parts, Json);

    public static string SmsJson(SmsKind kind, string message, string? code) =>
        JsonSerializer.Serialize(new { kind = kind.ToString(), message, code }, Json);

    public static string EmailJson(string subject, string body) =>
        JsonSerializer.Serialize(new { subject, body }, Json);
}

internal sealed record PushPayloadParts(
    string Title,
    string Body,
    string? ClickPath,
    string? MediaPath,
    string P256dh,
    string Auth);
