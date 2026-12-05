using OrderPro.Modules.Engagement.Domain.PushCampaigns;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Engagement.Application.Notifications.Queries.GetNotification;

internal sealed class GetNotificationQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetNotificationQuery, NotificationInboxResponse>
{
    public async Task<Result<NotificationInboxResponse>> Handle(
        GetNotificationQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string recipientSql =
            """
            SELECT COUNT(1)
            FROM [engagement].PushCampaignRecipients AS r
            WHERE r.CampaignId = @Id
              AND r.UserId = @ActorId
              AND r.Status = @Status;
            """;
        int sent = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            recipientSql,
            new { request.Id, request.ActorId, Status = CampaignRecipientStatus.Sent.ToString() }, cancellationToken: cancellationToken));
        if (sent == 0)
        {
            return Result.Failure<NotificationInboxResponse>(CampaignErrors.NotificationNotFound(request.Id));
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
        NotificationInboxResponse? row = await connection.QuerySingleOrDefaultAsync<NotificationInboxResponse>(new CommandDefinition(
            sql,
            new { request.Id }, cancellationToken: cancellationToken));
        return row is null
            ? Result.Failure<NotificationInboxResponse>(CampaignErrors.NotificationNotFound(request.Id))
            : row;
    }
}
