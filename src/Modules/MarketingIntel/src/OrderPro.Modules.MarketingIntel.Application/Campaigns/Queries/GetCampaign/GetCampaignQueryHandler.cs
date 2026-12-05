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
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT
                c.Id,
                c.Title,
                c.Objective,
                c.Channel,
                c.Status,
                c.SegmentId,
                s.Name AS SegmentName,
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
            LEFT JOIN [marketingintel].[Segments] AS s ON s.Id = c.SegmentId
            WHERE c.Id = @Id;
            """;

        CampaignRow? row = await connection.QuerySingleOrDefaultAsync<CampaignRow>(
            new CommandDefinition(sql, new { request.Id }, cancellationToken: cancellationToken));

        return row is null
            ? Result.Failure<CampaignDetail>(MarketingIntelErrors.NotFound)
            : new CampaignDetail(
                row.Id,
                row.Title,
                row.Objective,
                row.Channel,
                row.Status,
                NamedOrNull(row.SegmentId, row.SegmentName),
                row.ControlRate,
                row.FrequencyCapCount,
                row.FrequencyCapHours,
                row.MessageTitle,
                row.MessageBody,
                row.VariantBTitle,
                row.VariantBBody,
                row.VariantBRate,
                row.CreatedBy,
                row.ApprovedBy,
                row.ApprovedAtUtc,
                row.KillRequested,
                row.CreatedAtUtc,
                row.UpdatedAtUtc,
                row.LandingPath,
                row.BudgetLimit,
                row.BudgetSpent,
                row.CostPerMessage,
                row.MinChurnScore,
                row.MinPropensityScore,
                row.RequireInStockProductId,
                row.Hypothesis,
                row.ScheduledAtUtc,
                row.KpiName,
                row.ConversionWindowDays,
                row.ScenarioType);
    }

    private static CampaignNamedRef? NamedOrNull(Guid? id, string? name) =>
        id is Guid value && value != Guid.Empty
            ? new CampaignNamedRef(value, name ?? string.Empty)
            : null;

    private sealed record CampaignRow(
        Guid Id,
        string Title,
        string Objective,
        string Channel,
        string Status,
        Guid? SegmentId,
        string? SegmentName,
        decimal ControlRate,
        int FrequencyCapCount,
        int FrequencyCapHours,
        string MessageTitle,
        string MessageBody,
        string VariantBTitle,
        string VariantBBody,
        decimal VariantBRate,
        Guid? CreatedBy,
        Guid? ApprovedBy,
        DateTime? ApprovedAtUtc,
        bool KillRequested,
        DateTime CreatedAtUtc,
        DateTime UpdatedAtUtc,
        string LandingPath,
        decimal? BudgetLimit,
        decimal BudgetSpent,
        decimal CostPerMessage,
        decimal? MinChurnScore,
        decimal? MinPropensityScore,
        Guid? RequireInStockProductId,
        string Hypothesis,
        DateTime? ScheduledAtUtc,
        string KpiName,
        int ConversionWindowDays,
        string ScenarioType);
}
