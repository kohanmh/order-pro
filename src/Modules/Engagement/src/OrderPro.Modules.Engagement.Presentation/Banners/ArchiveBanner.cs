using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Engagement.Application.Banners.Commands.ArchiveBanner;

namespace OrderPro.Modules.Engagement.Presentation.Banners;

internal sealed class ArchiveBanner : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapDelete("engagement/admin/banners/{id:guid}", async (
            Guid id,
            string? idempotencyKey,
            string? rowVersion,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result result = await sender.Send(
                new ArchiveBannerCommand(id, rowVersion ?? string.Empty, idempotencyKey ?? string.Empty),
                cancellationToken);

            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.Archive)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Banners);
    }
}
