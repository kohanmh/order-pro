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
        app.MapGet("engagement/banners", async (
            Guid? customerId,
            string? customerCategoryIds,
            string? searchTerm,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Guid[] categories = ParseIds(customerCategoryIds);
            Result<IReadOnlyList<HomepageBannerResponse>> result =
                await sender.Send(new GetHomepageBannersQuery(customerId, categories, searchTerm ?? ""), cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CustomerPromotionsRead)
        .Produces<Result<IReadOnlyList<HomepageBannerResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Banners);
    }

    private static Guid[] ParseIds(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return [];
        }

        return raw
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(x => Guid.TryParse(x, out Guid id) ? id : Guid.Empty)
            .Where(x => x != Guid.Empty)
            .ToArray();
    }
}
