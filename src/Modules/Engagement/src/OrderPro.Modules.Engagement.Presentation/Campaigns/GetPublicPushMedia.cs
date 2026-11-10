using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Engagement.Application.Abstractions.Media;
using OrderPro.Modules.Engagement.Application.Banners.Queries.GetPublicBannerMedia;
using OrderPro.Modules.Engagement.Application.Campaigns.Queries.GetPublicPushMedia;

namespace OrderPro.Modules.Engagement.Presentation.Campaigns;

internal sealed class GetPublicPushMedia : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("engagement/public/push-media/{name}", async (
            string name,
            ISender sender,
            IPushMediaStore mediaStore,
            HttpContext httpContext,
            CancellationToken cancellationToken) =>
        {
            Result<PublicMediaKeyResponse> result =
                await sender.Send(new GetPublicPushMediaQuery(name), cancellationToken);
            if (result.IsFailure)
            {
                return Results.NotFound();
            }

            MediaAsset? asset = mediaStore.TryOpen(result.Value.MediaObjectKey);
            if (asset is null)
            {
                return Results.NotFound();
            }

            httpContext.Response.Headers.CacheControl = "public,max-age=31536000,immutable";
            return Results.Stream(asset.Content, asset.ContentType, enableRangeProcessing: true);
        })
        .RequireAuthorization(Permissions.CustomerPromotionsRead)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Campaigns);
    }
}
