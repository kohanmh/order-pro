using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Engagement.Application.Abstractions.Media;
using OrderPro.Modules.Engagement.Application.Banners.Queries.GetPublicBannerMedia;

namespace OrderPro.Modules.Engagement.Presentation.Banners;

internal sealed class GetPublicBannerMedia : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("engagement/public/banners/{id:guid}/media", async (
            Guid id,
            ISender sender,
            IPushMediaStore mediaStore,
            CancellationToken cancellationToken) =>
        {
            Result<PublicMediaKeyResponse> result =
                await sender.Send(new GetPublicBannerMediaQuery(id), cancellationToken);
            if (result.IsFailure)
            {
                return Results.NotFound();
            }

            MediaAsset? asset = mediaStore.TryOpen(result.Value.MediaObjectKey);
            return asset is null
                ? Results.NotFound()
                : Results.Stream(asset.Content, asset.ContentType, enableRangeProcessing: true);
        })
        .RequireAuthorization(Permissions.CustomerPromotionsRead)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Banners);
    }
}
