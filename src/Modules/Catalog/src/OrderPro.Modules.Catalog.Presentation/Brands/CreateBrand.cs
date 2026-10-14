using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using OrderPro.Modules.Catalog.Application.Brands.Commands.CreateBrand;

namespace OrderPro.Modules.Catalog.Presentation.Brands;

internal sealed class CreateBrand : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("catalog/admin/brands", async (
            [FromForm] CreateBrandRequest request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            byte[]? imageContent = null;
            string? imageFileName = null;
            string? imageContentType = null;
            if (request.File is { Length: > 0 })
            {
                await using Stream stream = request.File.OpenReadStream();
                using var output = new MemoryStream();
                await stream.CopyToAsync(output, cancellationToken);
                imageContent = output.ToArray();
                imageFileName = request.File.FileName;
                imageContentType = request.File.ContentType ?? string.Empty;
            }

            var command = new CreateBrandCommand(
                Name: request.Name,
                Slug: request.Slug,
                IdempotencyKey: request.IdempotencyKey,
                LatinName: request.LatinName,
                ImageContent: imageContent,
                ImageFileName: imageFileName,
                ImageContentType: imageContentType,
                Priority: request.Priority,
                IsActive: request.IsActive,
                IsFavourite: request.IsFavourite);

            Result<Guid> result = await sender.Send(command, cancellationToken);

            return result.Match(id => Results.Created($"/catalog/admin/brands/{id}", new { id }), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CreateBrands)
        .Accepts<CreateBrandRequest>("multipart/form-data")
        .Produces<Result<Guid>>(StatusCodes.Status201Created, "application/json")
        .DisableAntiforgery()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Brands);
    }

    internal sealed class CreateBrandRequest
    {
        public string Name { get; init; } = string.Empty;
        public string Slug { get; init; } = string.Empty;
        public string? LatinName { get; init; }
        public int Priority { get; init; }
        public bool IsActive { get; init; } = true;
        public bool IsFavourite { get; init; }
        public string IdempotencyKey { get; init; } = string.Empty;
        public IFormFile? File { get; init; }
    }
}
