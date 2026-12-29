using System.Security.Claims;
using OrderPro.BuildingBlocks.Application.Authentication;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.GetAmazingProductCandidates;

namespace OrderPro.Modules.Engagement.Presentation.Promotions;

internal sealed class GetAmazingProductCandidates : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("engagement/promotions/amazing-candidates", async (
            Request request,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Guid userId = Guid.Empty;
            if (request.StoreId is Guid storeId && storeId != Guid.Empty)
            {
                if (!CurrentUser.TryGetId(claims, out userId))
                {
                    return Results.Unauthorized();
                }

                if (VisitorStoreSessionContract.TryRead(claims, out VisitorStoreSession session)
                    && (request.CustomerId != session.CustomerId || storeId != session.StoreId))
                {
                    return Results.Forbid();
                }
            }

            Result<AmazingProductCandidatesResponse> result = await sender.Send(
                new GetAmazingProductCandidatesQuery(
                    request.CustomerId,
                    request.CustomerCategoryIds ?? [],
                    request.StoreCategoryIds ?? [],
                    request.CouponCodes ?? [],
                    request.StoreId,
                    request.Page,
                    request.PageSize,
                    request.VendorBranchId,
                    request.BrandIds,
                    request.VendorIds,
                    request.CategoryIds,
                    request.Sort,
                    userId),
                cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CustomerPromotionsRead)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Promotions);
    }

    internal sealed class Request
    {
        public Guid CustomerId { get; init; }
        public Guid? StoreId { get; init; }
        public Guid? VendorBranchId { get; init; }
        public IReadOnlyList<Guid>? CustomerCategoryIds { get; init; }
        public IReadOnlyList<Guid>? StoreCategoryIds { get; init; }
        public IReadOnlyList<string>? CouponCodes { get; init; }
        public IReadOnlyList<Guid>? BrandIds { get; init; }
        public IReadOnlyList<Guid>? VendorIds { get; init; }
        public IReadOnlyList<Guid>? CategoryIds { get; init; }
        public string? Sort { get; init; }
        public int Page { get; init; } = 1;
        public int PageSize { get; init; } = 10;
    }
}
