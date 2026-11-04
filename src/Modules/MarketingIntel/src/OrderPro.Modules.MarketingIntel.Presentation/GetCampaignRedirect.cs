using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.MarketingIntel.Application.Campaigns.Queries.CampaignLandings;

namespace OrderPro.Modules.MarketingIntel.Presentation;

internal sealed class GetCampaignRedirect : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("marketing-intel/campaigns/{id:guid}/redirect", async (
            Guid id,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<CampaignLanding> result = await sender.Send(
                new GetCampaignLandingQuery(id),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.MarketingIntel);
    }
}
