using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Catalog.Application.ProductImages.Commands.ArchiveProductImage;

namespace OrderPro.Modules.Catalog.Presentation.ProductImages;

internal sealed class ArchiveProductImage : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapDelete("catalog/admin/product-images/{id:guid}", async (
            Guid id,
            string? idempotencyKey,
            string? rowVersion,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            var command = new ArchiveProductImageCommand(
                Id: id,
                RowVersion: rowVersion ?? string.Empty,
                IdempotencyKey: idempotencyKey ?? string.Empty);

            Result result = await sender.Send(command, cancellationToken);

            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.DeleteProductImages)
        .Produces(StatusCodes.Status403Forbidden)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.ProductImages);
    }
}
