using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Engagement.Application.Banners.Queries.GetHomepageBanners;

namespace OrderPro.Modules.Engagement.Presentation.Banners;

internal sealed class GetHomepageBanners : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("engagement/banners", async (ISender sender, CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<HomepageBannerResponse>> result =
                await sender.Send(new GetHomepageBannersQuery(), cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .Produces<Result<IReadOnlyList<HomepageBannerResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Banners);
    }
}
