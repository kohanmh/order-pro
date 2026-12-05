using OrderPro.Modules.Engagement.Domain.PushCampaigns;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Campaigns.Queries.GetAdminPushCampaigns;

namespace OrderPro.Modules.Engagement.Application.Campaigns.Queries.GetAdminPushCampaign;

internal sealed class GetAdminPushCampaignQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAdminPushCampaignQuery, PushCampaignAdminResponse>
{
    public async Task<Result<PushCampaignAdminResponse>> Handle(
        GetAdminPushCampaignQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT
                c.Id,
                c.Title,
                c.AudienceKind,
                c.MediaKind,
                c.Status,
                c.RecipientCount,
                c.SubscriptionCount,
                c.SentCount,
                c.FailedCount,
                c.CreatedAtUtc,
                c.RowVersion
            FROM [engagement].PushCampaigns AS c
            WHERE c.Id = @Id;
            """;
        PushCampaignAdminRow? row = await connection.QuerySingleOrDefaultAsync<PushCampaignAdminRow>(new CommandDefinition(
            sql,
            new { request.Id }, cancellationToken: cancellationToken));
        return row is null
            ? Result.Failure<PushCampaignAdminResponse>(CampaignErrors.NotFound(request.Id))
            : PushCampaignAdminMapping.ToResponse(row);
    }
}
