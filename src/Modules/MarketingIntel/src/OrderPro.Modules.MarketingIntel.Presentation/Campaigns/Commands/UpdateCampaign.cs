using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.MarketingIntel.Application.Campaigns.Commands.Update;

namespace OrderPro.Modules.MarketingIntel.Presentation;

internal sealed class UpdateCampaign : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPut("marketing-intel/campaigns/{id:guid}", async (
            Guid id,
            Request body,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result result = await sender.Send(
                new UpdateIntelCampaignCommand(
                    id,
                    body.Title,
                    body.Objective,
                    body.SegmentId,
                    body.ControlRate,
                    body.VariantBRate,
                    body.FrequencyCapCount,
                    body.FrequencyCapHours,
                    body.MessageTitle,
                    body.MessageBody,
                    body.VariantBTitle,
                    body.VariantBBody,
                    body.LandingPath,
                    body.BudgetLimit,
                    body.CostPerMessage,
                    body.MinChurnScore,
                    body.MinPropensityScore,
                    body.RequireInStockProductId,
                    body.Hypothesis,
                    body.ScheduledAtUtc,
                    body.KpiName,
                    body.ConversionWindowDays < 1 ? 14 : body.ConversionWindowDays,
                    body.ScenarioType),
                cancellationToken);
            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageCampaigns)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.MarketingIntel);
    }

    internal sealed class Request
    {
        public string Title { get; init; } = string.Empty;
        public string? Objective { get; init; }
        public Guid? SegmentId { get; init; }
        public decimal ControlRate { get; init; }
        public decimal VariantBRate { get; init; }
        public int FrequencyCapCount { get; init; }
        public int FrequencyCapHours { get; init; }
        public string? MessageTitle { get; init; }
        public string? MessageBody { get; init; }
        public string? VariantBTitle { get; init; }
        public string? VariantBBody { get; init; }
        public string? LandingPath { get; init; }
        public decimal? BudgetLimit { get; init; }
        public decimal CostPerMessage { get; init; }
        public decimal? MinChurnScore { get; init; }
        public decimal? MinPropensityScore { get; init; }
        public Guid? RequireInStockProductId { get; init; }
        public string? Hypothesis { get; init; }
        public DateTime? ScheduledAtUtc { get; init; }
        public string? KpiName { get; init; }
        public int ConversionWindowDays { get; init; } = 14;
        public string? ScenarioType { get; init; }
    }
}
