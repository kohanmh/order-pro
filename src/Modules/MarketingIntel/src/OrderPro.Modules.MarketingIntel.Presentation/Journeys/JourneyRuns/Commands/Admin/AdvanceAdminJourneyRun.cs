using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.MarketingIntel.Application.JourneyRuns.Commands.JourneyRunTransition;

namespace OrderPro.Modules.MarketingIntel.Presentation.Admin;

internal sealed class AdvanceAdminJourneyRun : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("intelligence/admin/automation/journey-runs/{id:guid}/advance", async (
            Guid id,
            Request body,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result result = body.Exit
                ? await sender.Send(new CompleteJourneyRunCommand(id), cancellationToken)
                : await sender.Send(new AdvanceJourneyRunCommand(id, body.CurrentNode), cancellationToken);
            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.MarketingIntel);
    }

    internal sealed class Request
    {
        public string? CurrentNode { get; init; }
        public bool Exit { get; init; }
    }
}
