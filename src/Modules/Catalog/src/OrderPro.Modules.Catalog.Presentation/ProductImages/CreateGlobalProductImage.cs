using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Catalog.Application.ProductImages.Commands.CreateGlobalProductImage;

namespace OrderPro.Modules.Catalog.Presentation.ProductImages;

internal sealed class CreateGlobalProductImage : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("catalog/admin/product-images", async (
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            var command = new CreateGlobalProductImageCommand(
                ProductId: request.ProductId,
                ImagePath: request.ImagePath,
                IsPrimary: request.IsPrimary,
                SortOrder: request.SortOrder,
                IdempotencyKey: request.IdempotencyKey,
                AltText: request.AltText);

            Result<Guid> result = await sender.Send(command, cancellationToken);

            return result.Match(
                id => Results.Created($"/catalog/admin/product-images/{id}", new { id }),
                ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CreateProductImages)
        .Produces(StatusCodes.Status403Forbidden)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.ProductImages);
    }

    internal sealed class Request
    {
        public Guid ProductId { get; init; }
        public string ImagePath { get; init; } = string.Empty;
        public string? AltText { get; init; }
        public bool IsPrimary { get; init; }
        public int SortOrder { get; init; }
        public string IdempotencyKey { get; init; } = string.Empty;
    }
}
