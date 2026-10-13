using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Notification.Application.Abstractions.Data;
using OrderPro.Modules.Notification.Domain.Deliveries;

namespace OrderPro.Modules.Notification.Application.Deliveries.Commands.EnqueueOtp;

internal sealed class EnqueueOtpCommandHandler(
    IDeliveryRepository deliveries,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<EnqueueOtpCommand, int>
{
    public async Task<Result<int>> Handle(EnqueueOtpCommand request, CancellationToken cancellationToken)
    {
        Result<string> mobile = RecipientCanonical.Mobile(request.Mobile);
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
            request.IdempotencyKey.Trim(),
            dateTimeProvider.UtcNow,
            NotificationPurpose.Transactional,
            "internal");
        if (delivery.IsFailure)
        {
            return Result.Failure<int>(delivery.Error);
        }

        return await DeliveryEnqueue.SaveAsync(deliveries, unitOfWork, [delivery.Value], cancellationToken);
    }
}
