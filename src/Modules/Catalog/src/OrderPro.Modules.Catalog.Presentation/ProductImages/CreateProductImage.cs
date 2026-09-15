using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Catalog.Application.ProductImages.Commands.CreateProductImage;

namespace OrderPro.Modules.Catalog.Presentation.ProductImages;

internal sealed class CreateProductImage : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("catalog/admin/products/{productId:guid}/images", async (
            Guid productId,
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            var command = new CreateProductImageCommand(
                ProductId: productId,
                ImagePath: request.ImagePath,
                IsPrimary: request.IsPrimary,
                SortOrder: request.SortOrder,
                IdempotencyKey: request.IdempotencyKey,
                AltText: request.AltText);

            Result<Guid> result = await sender.Send(command, cancellationToken);

            return result.Match(
                id => Results.Created($"/catalog/admin/products/{productId}/images/{id}", new { id }),
                ApiResults.Problem);
        })
        .RequireAuthorization()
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
    }
}
