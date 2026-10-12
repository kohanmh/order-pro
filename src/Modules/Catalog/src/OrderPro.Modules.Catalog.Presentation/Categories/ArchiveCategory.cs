using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Catalog.Application.Categories.Commands.ArchiveCategory;

namespace OrderPro.Modules.Catalog.Presentation.Categories;

internal sealed class ArchiveCategory : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapDelete("catalog/admin/categories/{id:guid}", async (
            Guid id,
            string? idempotencyKey,
            string? rowVersion,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            var command = new ArchiveCategoryCommand(
                Id: id,
                RowVersion: rowVersion ?? string.Empty,
                IdempotencyKey: idempotencyKey ?? string.Empty);

            Result<ArchiveCategoryResponse> result = await sender.Send(command, cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.DeleteCategories)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Categories);
    }
}
