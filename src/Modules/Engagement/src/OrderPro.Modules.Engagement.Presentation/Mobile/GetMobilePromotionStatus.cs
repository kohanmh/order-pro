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

            bool isVisitorSession = VisitorStoreSessionContract.TryRead(claims, out VisitorStoreSession session);
            if (isVisitorSession && (customerId != session.CustomerId || storeId != session.StoreId))
            {
                return Results.Forbid();
            }

            // Ordering carts are owned by the FieldSales actor; pricing uses the visitor subject.
            Guid actorUserId = isVisitorSession ? session.ActorId : userId;
            Guid pricingUserId = isVisitorSession ? session.SubjectId : userId;
            if (actorUserId == Guid.Empty || pricingUserId == Guid.Empty)
            {
                return Results.Unauthorized();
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
                actorUserId,
                customerId,
                storeId,
                promotionId,
                body.CartId,
                body.CartRowVersion,
                bearer,
                PricingUserId: pricingUserId,
                IsVisitorSession: isVisitorSession);

            Result<MobilePromotionStatusResponse> result = await sender.Send(query, cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CustomerPromotionsRead)
        .Produces<Result<MobilePromotionStatusResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Promotions);
    }
}

internal sealed record GetMobilePromotionStatusHttpRequest(
    Guid? CustomerId = null,
    Guid? StoreId = null,
    Guid? CartId = null,
    string? CartRowVersion = null);
