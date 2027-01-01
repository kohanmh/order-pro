using System.Security.Claims;
using OrderPro.BuildingBlocks.Infrastructure.Authentication;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.MarketingIntel.Domain;
using MediatR;
using OrderPro.Modules.MarketingIntel.Application.Campaigns.Commands.Create;

namespace OrderPro.Modules.MarketingIntel.Presentation.Admin;

internal sealed class CreateAdminCampaign : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("intelligence/admin/automation/campaigns", async (
            Request body,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!IntelAdmin.TryChannel(body.Channel, out IntelChannel channel))
            {
                return ApiResults.Problem(Result.Failure(MarketingIntelErrors.Invalid));
            }

            Result<Guid> result = await sender.Send(
                new CreateIntelCampaignCommand(
                    body.Title,
                    body.Objective,
                    channel,
                    body.SegmentId,
                    body.ControlRate,
                    body.VariantBRate,
                    body.FrequencyCapCount,
                    body.FrequencyCapHours,
                    body.MessageTitle,
                    body.MessageBody,
                    body.VariantBTitle,
                    body.VariantBBody,
                    claims.GetUserId(),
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
            return result.Match(id => Results.Ok(new { id }), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageCampaigns)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.MarketingIntel);
    }

    internal sealed class Request
    {
        public string Title { get; init; } = string.Empty;
        public string? Objective { get; init; }
        public string? Channel { get; init; }
        public Guid? SegmentId { get; init; }
        public decimal ControlRate { get; init; }
        public decimal VariantBRate { get; init; }
        public int FrequencyCapCount { get; init; }
        public int FrequencyCapHours { get; init; }
        public string? MessageTitle { get; init; }
        public string? MessageBody { get; init; }
        public string? VariantBTitle { get; init; }
        public string? VariantBBody { get; init; }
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
