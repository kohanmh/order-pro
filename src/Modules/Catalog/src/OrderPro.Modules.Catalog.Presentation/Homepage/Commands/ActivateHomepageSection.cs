using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Catalog.Application.Homepage.Commands.Activation;

namespace OrderPro.Modules.Catalog.Presentation.Homepage;

internal sealed class ActivateHomepageSection : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPatch("catalog/admin/homepage-sections/{id:guid}/activation", async (
            Guid id,
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            var command = new HomepageSectionActivationCommand(
                Id: id,
                IsActive: request.IsActive,
                IdempotencyKey: request.IdempotencyKey);

            Result result = await sender.Send(command, cancellationToken);

            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.UpdateHomepageSections)
        .Produces(StatusCodes.Status403Forbidden)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Homepage);
    }

    internal sealed class Request
    {
        public bool IsActive { get; init; }
        public string IdempotencyKey { get; init; } = string.Empty;
    }
}
