using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.MarketingIntel.Application.Models.Commands.Update;
using MediatR;

namespace OrderPro.Modules.MarketingIntel.Presentation.Admin;

internal sealed class UpdateAdminModel : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPut("intelligence/admin/models/{id:guid}", async (
            Guid id,
            Request body,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result result = await sender.Send(
                new UpdateModelCommand(
                    id,
                    body.Name,
                    body.Version ?? string.Empty,
                    body.MetricsJson,
                    body.FeatureSchemaJson,
                    body.OwnerId,
                    body.Notes),
                cancellationToken);
            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.View)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.MarketingIntel);
    }

    internal sealed class Request
    {
        public string Name { get; init; } = string.Empty;
        public string? Version { get; init; }
        public string? MetricsJson { get; init; }
        public string? FeatureSchemaJson { get; init; }
        public Guid? OwnerId { get; init; }
        public string? Notes { get; init; }
    }
}
