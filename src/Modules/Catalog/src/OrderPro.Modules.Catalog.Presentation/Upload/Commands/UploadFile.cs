using MediatR;
using Microsoft.AspNetCore.Mvc;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Catalog.Application.Upload.Commands.UploadFile;

namespace OrderPro.Modules.Catalog.Presentation.Upload;

internal sealed class UploadFile : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("catalog/upload", async (
            [FromForm] Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (request.File is null || request.File.Length == 0)
            {
                return Results.BadRequest();
            }

            await using Stream stream = request.File.OpenReadStream();
            using var output = new MemoryStream();
            await stream.CopyToAsync(output, cancellationToken);

            var command = new UploadFileCommand(
                output.ToArray(),
                request.File.FileName,
                request.File.ContentType ?? string.Empty,
                request.Group);

            Result<UploadFileResponse> result = await sender.Send(command, cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.UploadCatalogMedia)
        .Accepts<Request>("multipart/form-data")
        .Produces<UploadFileResponse>()
        .DisableAntiforgery()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Catalog);
    }

    internal sealed class Request
    {
        public IFormFile? File { get; init; }
        public string Group { get; init; } = string.Empty;
    }
}
