using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Pricing.Application.Upload.Commands.UploadFile;

namespace OrderPro.Modules.Pricing.Presentation.Upload;

internal sealed class UploadFile : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("pricing/upload", async (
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
        .RequireAuthorization()
        .Accepts<Request>("multipart/form-data")
        .Produces<UploadFileResponse>()
        .DisableAntiforgery()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Pricing);
    }

    internal sealed class Request
    {
        public IFormFile? File { get; init; }
        public string Group { get; init; } = string.Empty;
    }
}
