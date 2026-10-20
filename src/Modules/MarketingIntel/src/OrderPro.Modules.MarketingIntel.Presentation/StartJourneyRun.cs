using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.MarketingIntel.Application.JourneyRuns.Commands.CreateJourneyRun;
using MediatR;

namespace OrderPro.Modules.MarketingIntel.Presentation;

internal sealed class StartJourneyRun : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("marketing-intel/journey-runs", async (
            Request body,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<Guid> result = await sender.Send(
                new CreateJourneyRunCommand(
                    body.JourneyId,
                    body.UserId,
                    body.CustomerId,
                    body.ContextJson,
                    body.WaitUntilUtc),
                cancellationToken);
            return result.Match(runId => Results.Ok(new { id = runId }), ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.MarketingIntel);
    }

    internal sealed class Request
    {
        public Guid JourneyId { get; init; }
        public Guid UserId { get; init; }
        public Guid? CustomerId { get; init; }
        public string? ContextJson { get; init; }
        public DateTime? WaitUntilUtc { get; init; }
    }
}
