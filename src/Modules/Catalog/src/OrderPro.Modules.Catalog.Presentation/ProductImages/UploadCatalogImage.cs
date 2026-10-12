using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Catalog.Application.ProductImages.Commands.UploadCatalogImage;

namespace OrderPro.Modules.Catalog.Presentation.ProductImages;

internal sealed class UploadCatalogImage : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("catalog/admin/media", async (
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

            Result<UploadCatalogImageResponse> result = await sender.Send(
                new UploadCatalogImageCommand(output.ToArray()),
                cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.UploadCatalogMedia)
        .Produces(StatusCodes.Status403Forbidden)
        .DisableAntiforgery()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.ProductImages);
    }
}
