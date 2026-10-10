using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Campaigns.Queries.GetAdminPushCampaigns;
using OrderPro.Modules.Engagement.Domain.Campaigns;

namespace OrderPro.Modules.Engagement.Application.Notifications.Queries.GetNotification;

internal sealed class GetNotificationQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetNotificationQuery, PushCampaignAdminResponse>
{
    public async Task<Result<PushCampaignAdminResponse>> Handle(
        GetNotificationQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string recipientSql =
            """
            SELECT COUNT(1)
            FROM [engagement].PushCampaignRecipients AS r
            WHERE r.CampaignId = @Id
              AND r.UserId = @ActorId
              AND r.Status = @Status;
            """;
        int sent = await connection.ExecuteScalarAsync<int>(
            recipientSql,
            new { request.Id, request.ActorId, Status = CampaignRecipientStatus.Sent.ToString() });
        if (sent == 0)
        {
            return Result.Failure<PushCampaignAdminResponse>(CampaignErrors.NotificationNotFound(request.Id));
        }

        const string sql =
            """
            SELECT c.Id, c.Title, c.Body, c.AudienceKind, c.TargetPath, c.MediaObjectKey, c.MediaKind,
                   c.PosterObjectKey, c.LastError, c.Status,
                   c.RecipientCount, c.SubscriptionCount, c.SentCount, c.FailedCount, c.CreatedAtUtc,
                   c.RowVersion, c.AudienceSpecification
            FROM [engagement].PushCampaigns AS c
            WHERE c.Id = @Id;
            """;
        PushCampaignAdminRow? row = await connection.QuerySingleOrDefaultAsync<PushCampaignAdminRow>(
            sql,
            new { request.Id });
        return row is null
            ? Result.Failure<PushCampaignAdminResponse>(CampaignErrors.NotificationNotFound(request.Id))
            : PushCampaignAdminMapping.ToResponse(row);
    }
}
