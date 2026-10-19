using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.MarketingIntel.Application.Commands;
using MediatR;

namespace OrderPro.Modules.MarketingIntel.Presentation.Admin;

internal sealed class TransitionAdminModel : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("intelligence/admin/models/{id:guid}/transition", async (
            Guid id,
            Request body,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result result = await sender.Send(
                new TransitionModelCommand(id, body.Action ?? string.Empty),
                cancellationToken);
            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.View)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.MarketingIntel);
    }

    internal sealed class Request
    {
        public string? Action { get; init; }
    }
}
