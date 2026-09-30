using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.GetPromotionDiscovery;

namespace OrderPro.Modules.Engagement.Presentation.Mobile;

internal sealed class GetMobilePromotions : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("mobile/portal/promotions", async (ISender sender, CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<PromotionDiscoveryResponse>> result =
                await sender.Send(new GetPromotionsQuery(), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Promotions);
    }
}
