using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.MarketingIntel.Application.Commands;
using MediatR;

namespace OrderPro.Modules.MarketingIntel.Presentation.Admin;

internal sealed class CreateAdminSegment : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("intelligence/admin/segments", async (
            Request body,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<Guid> result = await sender.Send(
                new CreateSegmentCommand(body.Name, body.QueryDefinition),
                cancellationToken);
            return result.Match(id => Results.Ok(new { id }), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.RunSegments)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.MarketingIntel);
    }

    internal sealed class Request
    {
        public string Name { get; init; } = string.Empty;
        public string? QueryDefinition { get; init; }
    }
}
