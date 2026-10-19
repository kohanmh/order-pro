using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.MarketingIntel.Application.Commands;
using MediatR;

namespace OrderPro.Modules.MarketingIntel.Presentation;

internal sealed class CaptureFeatureSnapshot : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("marketing-intel/feature-snapshots", async (
            Request body,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<Guid> result = await sender.Send(
                new CaptureFeatureSnapshotCommand(body.UserId, body.Version, body.ValuesJson),
                cancellationToken);
            return result.Match(snapshotId => Results.Ok(new { id = snapshotId }), ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.MarketingIntel);
    }

    internal sealed class Request
    {
        public Guid UserId { get; init; }
        public string? Version { get; init; }
        public string? ValuesJson { get; init; }
    }
}
