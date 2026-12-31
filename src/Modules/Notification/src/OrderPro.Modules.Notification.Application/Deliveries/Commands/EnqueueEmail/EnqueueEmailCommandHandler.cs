using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Notification.Application.Abstractions.Data;
using OrderPro.Modules.Notification.Application.Abstractions.Identity;
using OrderPro.Modules.Notification.Domain.Deliveries;

namespace OrderPro.Modules.Notification.Application.Deliveries.Commands.EnqueueEmail;

internal sealed class EnqueueEmailCommandHandler(
    IIdentityDirectory directory,
    IDeliveryCommandRepository deliveries,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<EnqueueEmailCommand, int>
{
    public async Task<Result<int>> Handle(EnqueueEmailCommand request, CancellationToken cancellationToken)
    {
        var recipients = new Dictionary<string, Guid?>(StringComparer.Ordinal);
        foreach (string email in request.Emails ?? [])
        {
            Result<string> canonical = RecipientCanonical.Email(email);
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
                if (string.IsNullOrWhiteSpace(contact.Email))
                {
                    continue;
                }

                Result<string> canonical = RecipientCanonical.Email(contact.Email);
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
        string payload = DeliveryEnqueue.EmailJson(request.Subject.Trim(), request.Body.Trim());
        var created = new List<Delivery>();
        foreach ((string email, Guid? userId) in recipients)
        {
            Result<Delivery> delivery = Delivery.Create(
                NotificationChannel.Email,
                userId,
                null,
                email,
                payload,
                request.CorrelationId,
                DeliveryKeys.ForRecipient(request.IdempotencyKey, email),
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
