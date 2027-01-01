using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.MarketingIntel.Domain;
using MediatR;
using OrderPro.Modules.MarketingIntel.Application.Segments.Commands.PreviewSegment;

namespace OrderPro.Modules.MarketingIntel.Presentation;

internal sealed class PreviewSegment : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("marketing-intel/segments/preview", async (
            Request body,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<SegmentPreview> result = await sender.Send(
                new PreviewSegmentCommand(body.SegmentId, body.RuleJson),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.RunSegments)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.MarketingIntel);
    }

    internal sealed class Request
    {
        public Guid? SegmentId { get; init; }
        public string? RuleJson { get; init; }
    }
}
