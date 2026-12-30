using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Catalog.Application.Homepage.Commands.DeleteHomepageSection;

namespace OrderPro.Modules.Catalog.Presentation.Homepage;

internal sealed class DeleteHomepageSection : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapDelete("catalog/admin/homepage-sections/{id:guid}", async (
            Guid id,
            string? idempotencyKey,
            string? rowVersion,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            var command = new DeleteHomepageSectionCommand(
                Id: id,
                RowVersion: rowVersion ?? string.Empty,
                IdempotencyKey: idempotencyKey ?? string.Empty);

            Result result = await sender.Send(command, cancellationToken);

            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.DeleteHomepageSections)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Homepage);
    }
}
