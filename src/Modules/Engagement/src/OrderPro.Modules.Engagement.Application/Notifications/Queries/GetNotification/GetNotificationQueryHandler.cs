using OrderPro.Modules.Engagement.Domain.PushCampaigns;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Engagement.Application.Notifications.Queries.GetNotification;

internal sealed class GetNotificationQueryHandler(INotificationInboxQueryRepository queries)
    : IQueryHandler<GetNotificationQuery, NotificationInboxResponse>
{
    public async Task<Result<NotificationInboxResponse>> Handle(
        GetNotificationQuery request,
        CancellationToken cancellationToken)
    {
        NotificationInboxResponse? row = await queries.GetAsync(request.Id, request.ActorId, cancellationToken);
        return row is null
            ? Result.Failure<NotificationInboxResponse>(CampaignErrors.NotificationNotFound(request.Id))
            : row;
    }
}
