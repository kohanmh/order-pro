using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.MarketingIntel.Application.Experiments.Commands.Update;
using MediatR;

namespace OrderPro.Modules.MarketingIntel.Presentation.Admin;

internal sealed class UpdateAdminExperiment : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPut("intelligence/admin/automation/experiments/{id:guid}", async (
            Guid id,
            Request body,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result result = await sender.Send(
                new UpdateExperimentCommand(
                    id,
                    body.Name,
                    body.Hypothesis,
                    body.CampaignId,
                    body.PrimaryMetric,
                    body.GuardrailMetric),
                cancellationToken);
            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.MarketingIntel);
    }

    internal sealed class Request
    {
        public string Name { get; init; } = string.Empty;
        public string? Hypothesis { get; init; }
        public Guid? CampaignId { get; init; }
        public string? PrimaryMetric { get; init; }
        public string? GuardrailMetric { get; init; }
    }
}
