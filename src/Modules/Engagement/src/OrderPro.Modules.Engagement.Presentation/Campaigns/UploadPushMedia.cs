using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Engagement.Application.Abstractions.Media;
using OrderPro.Modules.Engagement.Application.Campaigns.Commands.UploadPushMedia;

namespace OrderPro.Modules.Engagement.Presentation.Campaigns;

internal sealed class UploadPushMedia : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("engagement/admin/push-campaigns/media", async (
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

            byte[] content = await ReadBytesAsync(file, cancellationToken);
            IFormFile? poster = form.Files.GetFile("poster");
            byte[] posterBytes = poster is null ? [] : await ReadBytesAsync(poster, cancellationToken);

            Result<PushMediaSaveResult> result = await sender.Send(
                new UploadPushMediaCommand(
                    form["mediaType"].ToString(),
                    content,
                    file.FileName,
                    posterBytes,
                    poster?.FileName),
                cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.Manage)
        .DisableAntiforgery()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Campaigns);
    }

    private static async Task<byte[]> ReadBytesAsync(IFormFile file, CancellationToken cancellationToken)
    {
        await using Stream stream = file.OpenReadStream();
        using var output = new MemoryStream();
        await stream.CopyToAsync(output, cancellationToken);
        return output.ToArray();
    }
}
