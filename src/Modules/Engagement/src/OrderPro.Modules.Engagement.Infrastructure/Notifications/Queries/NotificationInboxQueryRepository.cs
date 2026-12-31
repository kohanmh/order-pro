using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Engagement.Application.Notifications.Queries;
using OrderPro.Modules.Engagement.Application.Notifications.Queries.GetNotification;
using OrderPro.Modules.Engagement.Domain.PushCampaigns;

namespace OrderPro.Modules.Engagement.Infrastructure.Notifications.Queries;

internal sealed class NotificationInboxQueryRepository(IDapperQueryExecutor<EngagementQueryModule> executor) : INotificationInboxQueryRepository
{
    public async Task<NotificationInboxResponse?> GetAsync(Guid id, Guid actorId, CancellationToken cancellationToken)
    {
        const string recipientSql =
            """
            SELECT COUNT(1)
            FROM [engagement].PushCampaignRecipients AS r
            WHERE r.CampaignId = @Id
              AND r.UserId = @ActorId
              AND r.Status = @Status;
            """;

        int sent = await executor.ExecuteScalarAsync<int>(QueryConsistency.Strong, "engagement.Notification.Recipient", recipientSql,
            new { Id = id, ActorId = actorId, Status = CampaignRecipientStatus.Sent.ToString() }, cancellationToken);
        if (sent == 0)
        {
            return null;
        }
        const string sql =
            """
            SELECT
                c.Id,
                c.Title,
                c.Body,
                c.TargetPath,
                c.MediaObjectKey,
                c.MediaKind,
                c.PosterObjectKey,
                c.CreatedAtUtc
            FROM [engagement].PushCampaigns AS c
            WHERE c.Id = @Id;
            """;

        return await executor.QuerySingleOrDefaultAsync<NotificationInboxResponse>(QueryConsistency.Strong, "engagement.Notification.Detail", sql, new { Id = id }, cancellationToken);
    }
}