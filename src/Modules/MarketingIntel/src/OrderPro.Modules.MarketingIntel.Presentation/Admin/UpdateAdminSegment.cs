using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;

namespace OrderPro.Modules.MarketingIntel.Presentation.Admin;

internal sealed class UpdateAdminSegment : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPut("intelligence/admin/segments/{id:guid}", async (
            Guid id,
            Request body,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result result = await sender.Send(
                new EditSegmentCommand(
                    id,
                    body.Name,
                    body.RuleJson ?? body.QueryDefinition,
                    body.OwnerId,
                    body.Version,
                    body.Description,
                    body.IsActive),
                cancellationToken);
            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.RunSegments)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.MarketingIntel);
    }

    internal sealed class Request
    {
        public string Name { get; init; } = string.Empty;
        public Guid? OwnerId { get; init; }
        public int? Version { get; init; }
        public string? Description { get; init; }
        public string? RuleJson { get; init; }
        public string? QueryDefinition { get; init; }
        public bool? IsActive { get; init; }
    }
}
