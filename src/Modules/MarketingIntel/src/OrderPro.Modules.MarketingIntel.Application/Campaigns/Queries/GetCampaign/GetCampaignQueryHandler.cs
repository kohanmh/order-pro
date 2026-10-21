using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Campaigns.Queries.GetCampaign;

internal sealed class GetCampaignQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetCampaignQuery, CampaignDetail>
{
    public async Task<Result<CampaignDetail>> Handle(GetCampaignQuery request, CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string sql =
            """
            SELECT
                c.Id,
                c.Title,
                c.Objective,
                c.Channel,
                c.Status,
                c.SegmentId,
                c.ControlRate,
                c.FrequencyCapCount,
                c.FrequencyCapHours,
                c.MessageTitle,
                c.MessageBody,
                c.VariantBTitle,
                c.VariantBBody,
                c.VariantBRate,
                c.CreatedBy,
                c.ApprovedBy,
                c.ApprovedAtUtc,
                c.KillRequested,
                c.CreatedAtUtc,
                c.UpdatedAtUtc,
                c.LandingUrl AS LandingPath,
                c.BudgetLimit,
                c.BudgetSpent,
                c.CostPerMessage,
                c.MinChurnScore,
                c.MinPropensityScore,
                c.RequireInStockProductId,
                c.Hypothesis,
                c.ScheduledAtUtc,
                c.KpiName,
                c.ConversionWindowDays,
                c.ScenarioType
            FROM [marketingintel].[Campaigns] AS c
            WHERE c.Id = @Id;
            """;

        CampaignDetail? row = await connection.QuerySingleOrDefaultAsync<CampaignDetail>(
            new CommandDefinition(sql, new { request.Id }, cancellationToken: cancellationToken));

        return row is null
            ? Result.Failure<CampaignDetail>(MarketingIntelErrors.NotFound)
            : row;
    }
}
