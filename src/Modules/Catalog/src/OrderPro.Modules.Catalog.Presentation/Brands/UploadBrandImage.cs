using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using OrderPro.Modules.Catalog.Application.Brands.Commands.UploadBrandImage;

namespace OrderPro.Modules.Catalog.Presentation.Brands;

internal sealed class UploadBrandImage : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("catalog/admin/brands/upload", async (
            [FromForm] UploadBrandImageRequest request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (request.File.Length == 0)
            {
                return Results.BadRequest();
            }

            await using Stream stream = request.File.OpenReadStream();

            using var output = new MemoryStream();

            await stream.CopyToAsync(output, cancellationToken);

            var command = new UploadBrandImageCommand(
                output.ToArray(),
                request.File.FileName,
                request.File.ContentType ?? string.Empty);

            Result<UploadBrandImageResponse> result = await sender.Send(
                command,
                cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.UpdateBrands)
        .Accepts<UploadBrandImageRequest>("multipart/form-data")
        .Produces<UploadBrandImageResponse>()
        .DisableAntiforgery()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Brands);
    }

    internal sealed record UploadBrandImageRequest(IFormFile File);
}
