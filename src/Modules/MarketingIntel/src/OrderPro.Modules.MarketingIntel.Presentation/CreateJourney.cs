using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.MarketingIntel.Application.Journeys.Commands.CreateJourney;
using MediatR;

namespace OrderPro.Modules.MarketingIntel.Presentation;

internal sealed class CreateJourney : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("marketing-intel/journeys", async (
            Request body,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<Guid> result = await sender.Send(
                new CreateJourneyCommand(body.Name, body.Json),
                cancellationToken);
            return result.Match(id => Results.Ok(new { id }), ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.MarketingIntel);
    }

    internal sealed class Request
    {
        public string Name { get; init; } = string.Empty;
        public string? Json { get; init; }
    }
}
