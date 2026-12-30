using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Catalog.Application.ProductImages.Commands.UpdateProductImage;

namespace OrderPro.Modules.Catalog.Presentation.ProductImages;

internal sealed class UpdateProductImage : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPut("catalog/admin/products/{productId:guid}/images/{id:guid}", async (
            Guid productId,
            Guid id,
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            var command = new UpdateProductImageCommand(
                ProductId: productId,
                Id: id,
                ImagePath: request.ImagePath,
                IsPrimary: request.IsPrimary,
                SortOrder: request.SortOrder,
                RowVersion: request.RowVersion,
                IdempotencyKey: request.IdempotencyKey,
                AltText: request.AltText);

            Result result = await sender.Send(command, cancellationToken);

            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.UpdateProductImages)
        .Produces(StatusCodes.Status403Forbidden)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.ProductImages);
    }

    internal sealed class Request
    {
        public string ImagePath { get; init; } = string.Empty;
        public string? AltText { get; init; }
        public bool IsPrimary { get; init; }
        public int SortOrder { get; init; }
        public string IdempotencyKey { get; init; } = string.Empty;
        public string RowVersion { get; init; } = string.Empty;
    }
}
