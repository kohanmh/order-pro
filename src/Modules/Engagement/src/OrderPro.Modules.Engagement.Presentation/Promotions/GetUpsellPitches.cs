using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.GetPromotionDiscovery;

namespace OrderPro.Modules.Engagement.Presentation.Promotions;

internal sealed class GetUpsellPitches : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("engagement/promotions/upsell-pitches", async (
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<UpsellPitchResponse>> result =
                await sender.Send(new GetUpsellPitchesQuery(request.Lines ?? []), cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CustomerPromotionsRead)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Promotions);
    }

    internal sealed class Request
    {
        public IReadOnlyList<UpsellPitchLineInput>? Lines { get; init; }
    }
}
