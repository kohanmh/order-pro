using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.BuildingBlocks.Application.Authentication;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.GetMobilePromotionProducts;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.GetMobilePromotions;
using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.Presentation.Mobile;

internal sealed class GetMobilePromotionProducts : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("mobile/portal/promotions/{promotionId:guid}/products", async (
            Guid promotionId,
            [AsParameters] GetMobilePromotionProductsRequest request,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(claims, out Guid userId))
            {
                return Results.Unauthorized();
            }
            if (request.CustomerId is not Guid customerId
                || request.StoreId is not Guid storeId
                || customerId == Guid.Empty
                || storeId == Guid.Empty
                || promotionId == Guid.Empty)
            {
                return ApiResults.Problem(Result.Failure(DiscountErrors.StoreScopeRequired));
            }
            if (VisitorStoreSessionContract.TryRead(claims, out VisitorStoreSession session)
                && (customerId != session.CustomerId || storeId != session.StoreId))
            {
                return Results.Forbid();
            }

            Result<MobilePromotionProductsResponse> result = await sender.Send(
                new GetMobilePromotionProductsQuery(
                    userId,
                    customerId,
                    storeId,
                    promotionId,
                    request.Page,
                    request.PageSize ?? 50,
                    request.SearchTerm ?? string.Empty),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CustomerPromotionsRead)
        .Produces<Result<MobilePromotionProductsResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Promotions);
    }
}

internal sealed class GetMobilePromotionProductsRequest
{
    public int Page { get; init; } = 1;
    public int? PageSize { get; init; } = 50;
    public Guid? CustomerId { get; init; }
    public Guid? StoreId { get; init; }
    public string? SearchTerm { get; init; }
}
