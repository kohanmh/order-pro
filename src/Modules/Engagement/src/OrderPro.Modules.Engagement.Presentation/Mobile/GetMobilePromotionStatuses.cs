using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using MediatR;
using OrderPro.BuildingBlocks.Application.Authentication;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.GetMobilePromotionStatuses;
using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.Presentation.Mobile;

internal sealed class GetMobilePromotionStatuses : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("mobile/portal/promotions/statuses", async (
            GetMobilePromotionStatusesHttpRequest? body,
            ClaimsPrincipal claims,
            HttpRequest httpRequest,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(claims, out Guid userId))
            {
                return Results.Unauthorized();
            }
            body ??= new GetMobilePromotionStatusesHttpRequest();
            if (body.CustomerId is not Guid customerId || customerId == Guid.Empty
                || body.StoreId is not Guid storeId || storeId == Guid.Empty)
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
            string bearer = httpRequest.Headers.Authorization.ToString();
            bearer = bearer.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
                ? bearer["Bearer ".Length..].Trim()
                : string.Empty;
            if (body.CartId is Guid && bearer.Length == 0)
            {
                return Results.Unauthorized();
            }
            Result<IReadOnlyList<MobilePromotionStatusBatchItem>> result = await sender.Send(
                new GetMobilePromotionStatusesQuery(
                    userId, customerId, storeId, body.PromotionIds ?? [], body.CartId,
                    body.CartRowVersion, bearer), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CustomerPromotionsRead)
        .Produces<Result<IReadOnlyList<MobilePromotionStatusBatchItem>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Promotions);
    }
}

internal sealed class GetMobilePromotionStatusesHttpRequest
{
    public Guid? CustomerId { get; init; }
    public Guid? StoreId { get; init; }
    public Guid? CartId { get; init; }
    public string? CartRowVersion { get; init; }
    public IReadOnlyList<Guid>? PromotionIds { get; init; }
}
