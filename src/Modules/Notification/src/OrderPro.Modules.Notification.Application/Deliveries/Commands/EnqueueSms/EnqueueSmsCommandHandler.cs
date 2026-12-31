using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Notification.Application.Abstractions.Data;
using OrderPro.Modules.Notification.Application.Abstractions.Identity;
using OrderPro.Modules.Notification.Domain.Deliveries;

namespace OrderPro.Modules.Notification.Application.Deliveries.Commands.EnqueueSms;

internal sealed class EnqueueSmsCommandHandler(
    IIdentityDirectory directory,
    IDeliveryCommandRepository deliveries,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<EnqueueSmsCommand, int>
{
    public async Task<Result<int>> Handle(EnqueueSmsCommand request, CancellationToken cancellationToken)
    {
        var recipients = new Dictionary<string, Guid?>(StringComparer.Ordinal);
        foreach (string mobile in request.Mobiles ?? [])
        {
            Result<string> canonical = RecipientCanonical.Mobile(mobile);
            if (canonical.IsFailure)
            {
                continue;
            }

            recipients.TryAdd(canonical.Value, null);
        }

        Guid[] userIds = [.. (request.UserIds ?? []).Where(id => id != Guid.Empty).Distinct()];
        if (userIds.Length > 0)
        {
            Result<IReadOnlyList<DirectoryContact>> contacts = await directory.GetContactsAsync(userIds, cancellationToken);
            if (contacts.IsFailure)
            {
                return Result.Failure<int>(contacts.Error);
            }

            foreach (DirectoryContact contact in contacts.Value)
            {
                Result<string> canonical = RecipientCanonical.Mobile(contact.Mobile);
                if (canonical.IsSuccess)
                {
                    recipients[canonical.Value] = contact.UserId;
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
        foreach ((string mobile, Guid? userId) in recipients)
        {
            Result<Delivery> delivery = Delivery.Create(
                NotificationChannel.Sms,
                userId,
                null,
                mobile,
                payload,
                request.CorrelationId,
                DeliveryKeys.ForRecipient(request.IdempotencyKey, mobile),
                now,
                request.Purpose,
                request.Actor);
            if (delivery.IsFailure)
            {
                return Result.Failure<int>(delivery.Error);
            }

            created.Add(delivery.Value);
        }

        return await DeliveryEnqueue.SaveAsync(deliveries, unitOfWork, created, cancellationToken);
    }
}
