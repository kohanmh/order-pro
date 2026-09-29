using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Notification.Application.Abstractions.Data;
using OrderPro.Modules.Notification.Application.Abstractions.Identity;
using OrderPro.Modules.Notification.Domain.Deliveries;

namespace OrderPro.Modules.Notification.Application.Deliveries.Commands.EnqueueSms;

internal sealed class EnqueueSmsCommandHandler(
    IIdentityDirectory directory,
    IDeliveryRepository deliveries,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<EnqueueSmsCommand, int>
{
    public async Task<Result<int>> Handle(EnqueueSmsCommand request, CancellationToken cancellationToken)
    {
        var recipients = new List<(Guid? UserId, string Mobile)>();
        foreach (string mobile in request.Mobiles ?? [])
        {
            string trimmed = mobile.Trim();
            if (trimmed.Length > 0)
            {
                recipients.Add((null, trimmed));
            }
        }

        Guid[] userIds = [.. (request.UserIds ?? []).Where(id => id != Guid.Empty).Distinct()];
        if (userIds.Length > 0)
        {
            IReadOnlyList<DirectoryContact> contacts = await directory.GetContactsAsync(userIds, cancellationToken);
            foreach (DirectoryContact contact in contacts)
            {
                if (!string.IsNullOrWhiteSpace(contact.Mobile))
                {
                    recipients.Add((contact.UserId, contact.Mobile));
                }
            }
        }

        if (recipients.Count == 0)
        {
            return Result.Failure<int>(NotificationErrors.RecipientsRequired);
        }

        DateTime now = dateTimeProvider.UtcNow;
        string payload = DeliveryEnqueue.SmsJson(SmsKind.Text, request.Message.Trim(), null);
        var created = new List<Delivery>();
        int index = 0;
        foreach ((Guid? userId, string mobile) in recipients)
        {
            Result<Delivery> delivery = Delivery.Create(
                NotificationChannel.Sms,
                userId,
                null,
                mobile,
                payload,
                request.CorrelationId,
                $"{request.IdempotencyKey}:{index++}:{mobile}",
                now);
            if (delivery.IsFailure)
            {
                return Result.Failure<int>(delivery.Error);
            }

            created.Add(delivery.Value);
        }

        return await DeliveryEnqueue.SaveAsync(deliveries, unitOfWork, created, cancellationToken);
    }
}
