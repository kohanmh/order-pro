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

            var query = new GetMobilePromotionStatusQuery(
                userId,
                customerId,
                storeId,
                promotionId,
                body.CartId,
                body.CartRowVersion,
                body.PaymentMethodId,
                body.CouponCodes ?? [],
                [
                    .. (body.Lines ?? []).Select(line => new MobilePromotionStatusLineRequest(
                        line.ItemId,
                        line.ProductId,
                        line.VendorId,
                        line.Quantity,
                        line.UnitPriceMinorUnits,
                        line.PiecesPerCarton,
                        line.CategoryIds ?? [],
                        line.VendorBranchId))
                ]);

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
    public Guid? PaymentMethodId { get; init; }
    public IReadOnlyList<string>? CouponCodes { get; init; }
    public IReadOnlyList<GetMobilePromotionStatusLineHttpRequest>? Lines { get; init; }
}

internal sealed class GetMobilePromotionStatusLineHttpRequest
{
    public Guid ItemId { get; init; }
    public Guid ProductId { get; init; }
    public Guid? VendorId { get; init; }
    public int Quantity { get; init; }
    public long UnitPriceMinorUnits { get; init; }
    public int PiecesPerCarton { get; init; }
    public IReadOnlyList<Guid>? CategoryIds { get; init; }
    public Guid? VendorBranchId { get; init; }
}
