using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Notification.Application.Abstractions.Data;
using OrderPro.Modules.Notification.Application.Abstractions.Identity;
using OrderPro.Modules.Notification.Domain.Deliveries;

namespace OrderPro.Modules.Notification.Application.Deliveries.Commands.EnqueuePush;

internal sealed class EnqueuePushCommandHandler(
    IIdentityDirectory directory,
    IDeliveryCommandRepository deliveries,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<EnqueuePushCommand, int>
{
    public async Task<Result<int>> Handle(EnqueuePushCommand request, CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<DirectorySubscription>> subscriptions = request.Broadcast
            ? await LoadBroadcastAsync(directory, cancellationToken)
            : await LoadForUsersAsync(directory, request.UserIds ?? [], cancellationToken);
        if (subscriptions.IsFailure)
        {
            return Result.Failure<int>(subscriptions.Error);
        }

        if (subscriptions.Value.Count == 0)
        {
            return 0;
        }

        DateTime now = dateTimeProvider.UtcNow;
        var created = new List<Delivery>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (DirectorySubscription subscription in subscriptions.Value)
        {
            if (!seen.Add(subscription.Endpoint.Trim()))
            {
                continue;
            }

            string payload = DeliveryEnqueue.PushJson(new PushPayloadParts(
                request.Title.Trim(),
                request.Body.Trim(),
                string.IsNullOrWhiteSpace(request.ClickPath) ? "/" : request.ClickPath,
                request.MediaPath,
                subscription.P256dh,
                subscription.Auth));
            Result<Delivery> delivery = Delivery.Create(
                NotificationChannel.Push,
                subscription.UserId,
                subscription.Id,
                subscription.Endpoint,
                payload,
                request.CorrelationId,
                DeliveryKeys.ForRecipient(request.IdempotencyKey, subscription.Id.ToString("N")),
                now,
                request.Purpose,
                request.Actor);
            if (delivery.IsFailure)
            {
                continue;
            }

            created.Add(delivery.Value);
        }

        return await DeliveryEnqueue.SaveAsync(deliveries, unitOfWork, created, cancellationToken);
    }

    private static async Task<Result<IReadOnlyList<DirectorySubscription>>> LoadForUsersAsync(
        IIdentityDirectory directory,
        IReadOnlyList<Guid> userIds,
        CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<DirectoryContact>> contacts = await directory.GetContactsAsync(userIds, cancellationToken);
        if (contacts.IsFailure)
        {
            return Result.Failure<IReadOnlyList<DirectorySubscription>>(contacts.Error);
        }

        return Result.Success<IReadOnlyList<DirectorySubscription>>(
            contacts.Value.SelectMany(contact => contact.Subscriptions).ToArray());
    }

    private static async Task<Result<IReadOnlyList<DirectorySubscription>>> LoadBroadcastAsync(
        IIdentityDirectory directory,
        CancellationToken cancellationToken)
    {
        List<DirectorySubscription> rows = [];
        Guid afterId = Guid.Empty;
        while (true)
        {
            Result<IReadOnlyList<DirectorySubscription>> page =
                await directory.GetActiveSubscriptionsAsync(afterId, 1000, cancellationToken);
            if (page.IsFailure)
            {
                return page;
            }

            if (page.Value.Count == 0)
            {
                break;
            }

            rows.AddRange(page.Value);
            afterId = page.Value[^1].Id;
            if (page.Value.Count < 1000)
            {
                break;
            }
        }

        return rows;
    }
}
