using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.MarketingIntel.Application.JourneyRuns.Commands.JourneyRunTransition;

namespace OrderPro.Modules.MarketingIntel.Presentation;

internal sealed class CancelJourneyRun : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("marketing-intel/journey-runs/{id:guid}/cancel", async (
            Guid id,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result result = await sender.Send(new CancelJourneyRunCommand(id), cancellationToken);
            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.MarketingIntel);
    }
}
