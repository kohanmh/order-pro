using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.MarketingIntel.Application.Segments.Commands.MaterializeSegment;

namespace OrderPro.Modules.MarketingIntel.Presentation;

internal sealed class MaterializeSegment : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("marketing-intel/segments/{id:guid}/materialize", async (
            Guid id,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<int> result = await sender.Send(new MaterializeSegmentCommand(id), cancellationToken);
            return result.Match(count => Results.Ok(new { added = count }), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.RunSegments)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.MarketingIntel);
    }
}
