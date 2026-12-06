using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.BuildingBlocks.Application.Authentication;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.GetMobilePromotionStatus;
using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.Presentation.Mobile;

internal sealed class GetMobilePromotionStatus : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("mobile/portal/promotions/{promotionId:guid}/status", async (
            Guid promotionId,
            GetMobilePromotionStatusHttpRequest? body,
            ClaimsPrincipal claims,
            HttpRequest httpRequest,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(claims, out Guid userId))
            {
                return Results.Unauthorized();
            }

            body ??= new GetMobilePromotionStatusHttpRequest();
            if (body.CustomerId is not Guid customerId
                || customerId == Guid.Empty
                || body.StoreId is not Guid storeId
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

            if (body.CartId is Guid && string.IsNullOrWhiteSpace(body.CartRowVersion))
            {
                return ApiResults.Problem(Result.Failure(DiscountErrors.InvalidRowVersion));
            }

            string bearer = string.Empty;
            if (body.CartId is Guid)
            {
                string authorization = httpRequest.Headers.Authorization.ToString();
                if (!authorization.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
                {
                    return Results.Unauthorized();
                }

                bearer = authorization["Bearer ".Length..].Trim();
                if (bearer.Length == 0)
                {
                    return Results.Unauthorized();
                }
            }

            var query = new GetMobilePromotionStatusQuery(
                userId,
                customerId,
                storeId,
                promotionId,
                body.CartId,
                body.CartRowVersion,
                bearer);

            Result<MobilePromotionStatusResponse> result = await sender.Send(query, cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CustomerPromotionsRead)
        .Produces<Result<MobilePromotionStatusResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Promotions);
    }
}

internal sealed class GetMobilePromotionStatusHttpRequest
{
    public Guid? CustomerId { get; init; }
    public Guid? StoreId { get; init; }
    public Guid? CartId { get; init; }
    public string? CartRowVersion { get; init; }
}
