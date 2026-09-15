using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Catalog.Application.Brands.Commands.CreateBrand;

namespace OrderPro.Modules.Catalog.Presentation.Brands;

internal sealed class CreateBrand : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("catalog/admin/brands", async (
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            var command = new CreateBrandCommand(
                Name: request.Name,
                Slug: request.Slug,
                IdempotencyKey: request.IdempotencyKey,
                LatinName: request.LatinName,
                ImagePath: request.ImagePath,
                Priority: request.Priority,
                IsActive: request.IsActive,
                IsFavourite: request.IsFavourite);

            Result<Guid> result = await sender.Send(command, cancellationToken);

            return result.Match(id => Results.Created($"/catalog/admin/brands/{id}", new { id }), ApiResults.Problem);
        })
        .RequireAuthorization()
        .Produces<Result<Guid>>(StatusCodes.Status201Created, "application/json")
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
    }
}
