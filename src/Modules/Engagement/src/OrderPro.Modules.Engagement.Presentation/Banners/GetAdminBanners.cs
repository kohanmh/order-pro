using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Engagement.Application.Banners.Queries.GetAdminBanners;

namespace OrderPro.Modules.Engagement.Presentation.Banners;

internal sealed class GetAdminBanners : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("engagement/admin/banners", async (
            int page,
            int pageSize,
            string? searchTerm,
            bool? isActive,
            DateTime? startsFromUtc,
            DateTime? startsToUtc,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<PaginatedResult<BannerAdminListItemResponse>> result =
                await sender.Send(new GetAdminBannersQuery(page, pageSize, searchTerm ?? string.Empty, isActive, startsFromUtc, startsToUtc), cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.Read)
        .Produces<Result<PaginatedResult<BannerAdminListItemResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Banners);
    }
}
