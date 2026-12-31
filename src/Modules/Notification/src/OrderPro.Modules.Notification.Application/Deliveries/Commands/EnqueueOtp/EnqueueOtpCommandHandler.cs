using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Notification.Application.Abstractions.Data;
using OrderPro.Modules.Notification.Domain.Deliveries;

namespace OrderPro.Modules.Notification.Application.Deliveries.Commands.EnqueueOtp;

internal sealed class EnqueueOtpCommandHandler(
    IDeliveryCommandRepository deliveries,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<EnqueueOtpCommand, int>
{
    public async Task<Result<int>> Handle(EnqueueOtpCommand request, CancellationToken cancellationToken)
    {
        string[] mobiles = request.Mobiles
            .Where(mobile => !string.IsNullOrWhiteSpace(mobile))
            .Select(mobile => mobile.Trim())
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        if (mobiles.Length == 0)
        {
            return Result.Failure<int>(NotificationErrors.InvalidPayload);
        }

        List<Delivery> created = [];
        for (int index = 0; index < mobiles.Length; index++)
        {
            Result<string> mobile = RecipientCanonical.Mobile(mobiles[index]);
            if (mobile.IsFailure)
            {
                return Result.Failure<int>(mobile.Error);
            }

            Result<Delivery> delivery = Delivery.Create(
                NotificationChannel.Sms,
                null,
                null,
                mobile.Value,
                DeliveryEnqueue.SmsJson(SmsKind.Otp, request.Code, request.Code),
                "otp",
                $"{request.IdempotencyKey.Trim()}:{index}",
                dateTimeProvider.UtcNow,
                NotificationPurpose.Transactional,
                "internal");
            if (delivery.IsFailure)
            {
                return Result.Failure<int>(delivery.Error);
            }

            created.Add(delivery.Value);
        }

        return await DeliveryEnqueue.SaveAsync(deliveries, unitOfWork, created, cancellationToken);
    }
}
