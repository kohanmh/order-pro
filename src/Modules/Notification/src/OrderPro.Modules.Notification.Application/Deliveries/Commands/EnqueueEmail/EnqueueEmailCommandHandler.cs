using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Notification.Application.Abstractions.Data;
using OrderPro.Modules.Notification.Application.Abstractions.Identity;
using OrderPro.Modules.Notification.Domain.Deliveries;

namespace OrderPro.Modules.Notification.Application.Deliveries.Commands.EnqueueEmail;

internal sealed class EnqueueEmailCommandHandler(
    IIdentityDirectory directory,
    IDeliveryRepository deliveries,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<EnqueueEmailCommand, int>
{
    public async Task<Result<int>> Handle(EnqueueEmailCommand request, CancellationToken cancellationToken)
    {
        var recipients = new List<(Guid? UserId, string Email)>();
        foreach (string email in request.Emails ?? [])
        {
            string trimmed = email.Trim();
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
                if (!string.IsNullOrWhiteSpace(contact.Email))
                {
                    recipients.Add((contact.UserId, contact.Email));
                }
            }
        }

        if (recipients.Count == 0)
        {
            return Result.Failure<int>(NotificationErrors.RecipientsRequired);
        }

        DateTime now = dateTimeProvider.UtcNow;
        string payload = DeliveryEnqueue.EmailJson(request.Subject.Trim(), request.Body.Trim());
        var created = new List<Delivery>();
        int index = 0;
        foreach ((Guid? userId, string email) in recipients)
        {
            Result<Delivery> delivery = Delivery.Create(
                NotificationChannel.Email,
                userId,
                null,
                email,
                payload,
                request.CorrelationId,
                $"{request.IdempotencyKey}:{index++}:{email}",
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
