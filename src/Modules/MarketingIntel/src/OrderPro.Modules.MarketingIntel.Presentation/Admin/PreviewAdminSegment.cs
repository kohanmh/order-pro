using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.MarketingIntel.Domain;
using MediatR;
using OrderPro.Modules.MarketingIntel.Application.Segments.Commands.PreviewSegment;

namespace OrderPro.Modules.MarketingIntel.Presentation.Admin;

internal sealed class PreviewAdminSegment : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("intelligence/admin/segments/{id:guid}/preview", async (
            Guid id,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<SegmentPreview> result = await sender.Send(new PreviewSegmentCommand(id, null), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.RunSegments)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.MarketingIntel);
    }
}
