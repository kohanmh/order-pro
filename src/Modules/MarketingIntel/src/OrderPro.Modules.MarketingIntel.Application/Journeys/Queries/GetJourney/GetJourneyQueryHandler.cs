using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Journeys.Queries.GetJourney;

internal sealed class GetJourneyQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetJourneyQuery, JourneyResponse>
{
    public async Task<Result<JourneyResponse>> Handle(GetJourneyQuery request, CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT
                j.Id,
                j.Name,
                j.DefinitionJson,
                j.TriggerType,
                j.LinkedCampaignId,
                c.Title AS CampaignName,
                j.IsActive,
                j.CreatedAtUtc
            FROM [marketingintel].[Journeys] AS j
            LEFT JOIN [marketingintel].[Campaigns] AS c ON c.Id = j.LinkedCampaignId
            WHERE j.Id = @Id;
            """;

        JourneyRow? row = await connection.QuerySingleOrDefaultAsync<JourneyRow>(
            new CommandDefinition(sql, new { request.Id }, cancellationToken: cancellationToken));
        if (row is null)
        {
            return Result.Failure<JourneyResponse>(MarketingIntelErrors.NotFound);
        }

        JourneyNamedRef? campaign = row.LinkedCampaignId is Guid campaignId
            ? new JourneyNamedRef(campaignId, row.CampaignName ?? string.Empty)
            : null;

        return new JourneyResponse(
            row.Id,
            row.Name,
            JourneyTriggerLabels.ToPersian(row.TriggerType),
            row.IsActive,
            row.DefinitionJson,
            campaign,
            row.CreatedAtUtc);
    }

    private sealed record JourneyRow(
        Guid Id,
        string Name,
        string DefinitionJson,
        string TriggerType,
        Guid? LinkedCampaignId,
        string? CampaignName,
        bool IsActive,
        DateTime CreatedAtUtc);
}
