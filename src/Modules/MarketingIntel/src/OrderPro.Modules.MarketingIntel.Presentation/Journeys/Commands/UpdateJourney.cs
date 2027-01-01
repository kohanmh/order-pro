using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.MarketingIntel.Application.Journeys.Commands.UpdateJourney;
using MediatR;

namespace OrderPro.Modules.MarketingIntel.Presentation;

internal sealed class UpdateJourney : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPut("marketing-intel/journeys/{id:guid}", async (
            Guid id,
            Request body,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result result = await sender.Send(
                new UpdateJourneyCommand(id, body.Name, body.Json, body.IsActive),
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
        public string? Json { get; init; }
        public bool IsActive { get; init; } = true;
    }
}
