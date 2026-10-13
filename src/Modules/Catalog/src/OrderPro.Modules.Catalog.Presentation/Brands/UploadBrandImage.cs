using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Catalog.Application.Brands.Commands.UploadBrandImage;

namespace OrderPro.Modules.Catalog.Presentation.Brands;

internal sealed class UploadBrandImage : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("catalog/admin/brands/upload", async (
            HttpContext httpContext,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!httpContext.Request.HasFormContentType)
            {
                return Results.BadRequest();
            }

            IFormCollection form = await httpContext.Request.ReadFormAsync(cancellationToken);
            IFormFile? file = form.Files.GetFile("file");
            if (file is null)
            {
                return Results.BadRequest();
            }

            await using Stream stream = file.OpenReadStream();
            using var output = new MemoryStream();
            await stream.CopyToAsync(output, cancellationToken);

            Result<UploadBrandImageResponse> result = await sender.Send(
                new UploadBrandImageCommand(output.ToArray(), file.FileName, file.ContentType ?? string.Empty),
                cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.UpdateBrands)
        .Produces<UploadBrandImageResponse>()
        .DisableAntiforgery()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Brands);
    }
}
