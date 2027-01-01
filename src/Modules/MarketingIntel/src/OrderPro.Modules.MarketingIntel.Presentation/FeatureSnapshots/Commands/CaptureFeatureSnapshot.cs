using System.Text.Json;
using OrderPro.BuildingBlocks.Presentation.Results;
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
                new AddFeatureSnapshotCommand(body.CustomerId, body.Version, ToJsonText(body.ValuesJson)),
                cancellationToken);
            return result.Match(snapshotId => Results.Ok(new { id = snapshotId }), ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.MarketingIntel);
    }

    internal sealed class Request
    {
        public Guid CustomerId { get; init; }
        public string? Version { get; init; }
        public JsonElement ValuesJson { get; init; }
    }

    private static string? ToJsonText(JsonElement valuesJson)
    {
        return valuesJson.ValueKind switch
        {
            JsonValueKind.Undefined or JsonValueKind.Null => null,
            JsonValueKind.String => valuesJson.GetString(),
            _ => valuesJson.GetRawText()
        };
    }
}
