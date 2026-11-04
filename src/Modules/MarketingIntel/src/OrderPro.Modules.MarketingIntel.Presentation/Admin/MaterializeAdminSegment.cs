using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.MarketingIntel.Application.Segments.Commands.MaterializeSegment;

namespace OrderPro.Modules.MarketingIntel.Presentation.Admin;

internal sealed class MaterializeAdminSegment : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("intelligence/admin/segments/{id:guid}/materialize", async (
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
