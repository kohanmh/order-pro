using MediatR;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Notification.Application.Deliveries.Commands.EnqueuePush;
using OrderPro.Modules.Notification.Application.Deliveries.Commands.EnqueueSms;
using OrderPro.Modules.Notification.Domain.Deliveries;
using OrderPro.Modules.Notification.PublicApi;

namespace OrderPro.Modules.Notification.Application.PublicApi;

public sealed class SelfFollowupEnqueuer(ISender sender)
{
    public async Task<Result<SelfFollowupCounts>> EnqueueAsync(
        Guid userId, string? actor, SelfFollowup request, CancellationToken cancellationToken)
    {
        Result<int> sms = await sender.Send(new EnqueueSmsCommand(
            [userId], null, request.Message, request.CorrelationId, $"{request.IdempotencyKey}-sms",
            NotificationPurpose.Transactional, actor), cancellationToken);
        if (sms.IsFailure)
        {
            return Result.Failure<SelfFollowupCounts>(sms.Error);
        }

        Result<int> push = await sender.Send(new EnqueuePushCommand(
            [userId], false, request.Title, request.Message, request.ClickPath, null, request.CorrelationId,
            $"{request.IdempotencyKey}-push", NotificationPurpose.Transactional, actor), cancellationToken);
        return push.IsFailure
            ? Result.Failure<SelfFollowupCounts>(push.Error)
            : Result.Success(new SelfFollowupCounts(sms.Value, push.Value));
    }
}
