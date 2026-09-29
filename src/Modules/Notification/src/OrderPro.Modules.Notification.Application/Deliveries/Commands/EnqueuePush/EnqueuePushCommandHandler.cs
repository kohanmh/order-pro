using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Notification.Application.Abstractions.Data;
using OrderPro.Modules.Notification.Application.Abstractions.Identity;
using OrderPro.Modules.Notification.Domain.Deliveries;

namespace OrderPro.Modules.Notification.Application.Deliveries.Commands.EnqueuePush;

internal sealed class EnqueuePushCommandHandler(
    IIdentityDirectory directory,
    IDeliveryRepository deliveries,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<EnqueuePushCommand, int>
{
    public async Task<Result<int>> Handle(EnqueuePushCommand request, CancellationToken cancellationToken)
    {
        IReadOnlyList<DirectorySubscription> subscriptions = request.Broadcast
            ? await LoadBroadcastAsync(directory, cancellationToken)
            : await LoadForUsersAsync(directory, request.UserIds ?? [], cancellationToken);

        if (subscriptions.Count == 0)
        {
            return 0;
        }

        DateTime now = dateTimeProvider.UtcNow;
        var created = new List<Delivery>();
        foreach (DirectorySubscription subscription in subscriptions)
        {
            string payload = DeliveryEnqueue.PushJson(new PushPayloadParts(
                request.Title.Trim(),
                request.Body.Trim(),
                request.ClickPath,
                request.MediaPath,
                subscription.P256dh,
                subscription.Auth));
            string key = $"{request.IdempotencyKey}:{subscription.Id:N}";
            Result<Delivery> delivery = Delivery.Create(
                NotificationChannel.Push,
                subscription.UserId,
                subscription.Id,
                subscription.Endpoint,
                payload,
                request.CorrelationId,
                key,
                now);
            if (delivery.IsFailure)
            {
                continue;
            }

            created.Add(delivery.Value);
        }

        return await DeliveryEnqueue.SaveAsync(deliveries, unitOfWork, created, cancellationToken);
    }

    private static async Task<IReadOnlyList<DirectorySubscription>> LoadForUsersAsync(
        IIdentityDirectory directory,
        IReadOnlyList<Guid> userIds,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<DirectoryContact> contacts = await directory.GetContactsAsync(userIds, cancellationToken);
        return contacts.SelectMany(contact => contact.Subscriptions).ToArray();
    }

    private static async Task<IReadOnlyList<DirectorySubscription>> LoadBroadcastAsync(
        IIdentityDirectory directory,
        CancellationToken cancellationToken)
    {
        List<DirectorySubscription> rows = [];
        Guid afterId = Guid.Empty;
        while (true)
        {
            IReadOnlyList<DirectorySubscription> page =
                await directory.GetActiveSubscriptionsAsync(afterId, 1000, cancellationToken);
            if (page.Count == 0)
            {
                break;
            }

            rows.AddRange(page);
            afterId = page[^1].Id;
            if (page.Count < 1000)
            {
                break;
            }
        }

        return rows;
    }
}
