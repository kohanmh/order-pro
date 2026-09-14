using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Catalog.Application.Brands.Commands.UpdateBrand;

namespace OrderPro.Modules.Catalog.Presentation.Brands;

internal sealed class UpdateBrand : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPut("catalog/admin/brands/{id:guid}", async (
            Guid id,
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            var command = new UpdateBrandCommand(
                Id: id,
                Name: request.Name,
                Slug: request.Slug,
                IsActive: request.IsActive,
                IsFavourite: request.IsFavourite,
                Priority: request.Priority,
                RowVersion: request.RowVersion,
                IdempotencyKey: request.IdempotencyKey,
                LatinName: request.LatinName,
                ImagePath: request.ImagePath);

            Result result = await sender.Send(command, cancellationToken);

            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Brands);
    }

    internal sealed class Request
    {
        public string Name { get; init; } = string.Empty;
        public string Slug { get; init; } = string.Empty;
        public string? LatinName { get; init; }
        public string? ImagePath { get; init; }
        public int Priority { get; init; }
        public bool IsActive { get; init; } = true;
        public bool IsFavourite { get; init; }
        public string IdempotencyKey { get; init; } = string.Empty;
        public string RowVersion { get; init; } = string.Empty;
    }
}
