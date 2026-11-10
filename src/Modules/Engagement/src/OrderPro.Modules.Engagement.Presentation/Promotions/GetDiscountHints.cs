using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.GetPromotionDiscovery;

namespace OrderPro.Modules.Engagement.Presentation.Promotions;

internal sealed class GetDiscountHints : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("engagement/promotions/hints", async (
            long subtotalMinorUnits,
            int quantity,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<DiscountHintResponse>> result = await sender.Send(
                new GetDiscountHintsQuery(Math.Max(0, subtotalMinorUnits), Math.Max(0, quantity)),
                cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CustomerPromotionsRead)
        .Produces<Result<IReadOnlyList<DiscountHintResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Promotions);
    }
}
