using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.BuildingBlocks.Application.Authentication;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.GetMobilePromotions;
using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.Presentation.Mobile;

internal sealed class GetMobilePromotions : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("mobile/portal/promotions", async (
            [AsParameters] GetMobilePromotionsRequest request,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(claims, out Guid userId))
            {
                return Results.Unauthorized();
            }

            if (request.CustomerId is not Guid customerId
                || customerId == Guid.Empty
                || request.StoreId is not Guid storeId
                || storeId == Guid.Empty)
            {
                return ApiResults.Problem(Result.Failure(DiscountErrors.StoreScopeRequired));
            }

            if (VisitorStoreSessionContract.TryRead(claims, out VisitorStoreSession session)
                && (customerId != session.CustomerId || storeId != session.StoreId))
            {
                return Results.Forbid();
            }

            var query = new GetMobilePromotionsQuery(
                userId,
                customerId,
                storeId,
                request.Page,
                request.PageSize ?? 10,
                request.SearchTerm ?? string.Empty);

            Result<PaginatedResult<MobilePromotionResponse>> result =
                await sender.Send(query, cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CustomerPromotionsRead)
        .Produces<Result<PaginatedResult<MobilePromotionResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Promotions);
    }
}

internal sealed class GetMobilePromotionsRequest
{
    public int Page { get; init; } = 1;
    public int? PageSize { get; init; } = 10;
    public Guid? CustomerId { get; init; }
    public Guid? StoreId { get; init; }
    public string? SearchTerm { get; init; }
}
