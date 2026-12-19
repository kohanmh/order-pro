using System.Security.Claims;
using OrderPro.BuildingBlocks.Application.Authentication;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.GetProductSchemes;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.GetPromotions;

namespace OrderPro.Modules.Engagement.Presentation.Promotions;

internal sealed class GetProductSchemes : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("engagement/promotions/product-schemes", async (
            Guid productId,
            Guid[]? categoryIds,
            int quantity,
            int piecesPerCarton,
            Guid? customerId,
            Guid[]? customerCategoryIds,
            Guid[]? storeCategoryIds,
            long? cartSubtotalMinorUnits,
            Guid[]? cartProductIds,
            int[]? cartProductQuantities,
            int[]? cartProductPiecesPerCarton,
            Guid? storeId,
            Guid? cartId,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Guid userId = Guid.Empty;
            if (storeId is Guid scopedStore && scopedStore != Guid.Empty)
            {
                if (!CurrentUser.TryGetId(claims, out userId))
                {
                    return Results.Unauthorized();
                }

                if (VisitorStoreSessionContract.TryRead(claims, out VisitorStoreSession session)
                    && (customerId != session.CustomerId || scopedStore != session.StoreId))
                {
                    return Results.Forbid();
                }
            }

            Result<IReadOnlyList<PromotionDiscoveryResponse>> result = await sender.Send(
                new GetProductSchemesQuery(
                    productId,
                    categoryIds ?? [],
                    quantity,
                    piecesPerCarton,
                    customerId,
                    customerCategoryIds ?? [],
                    storeCategoryIds ?? [],
                    Math.Max(0, cartSubtotalMinorUnits ?? 0),
                    cartProductIds ?? [],
                    cartProductQuantities ?? [],
                    cartProductPiecesPerCarton ?? [],
                    userId,
                    storeId,
                    cartId),
                cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CustomerPromotionsRead)
        .Produces<Result<IReadOnlyList<PromotionDiscoveryResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Promotions);
    }
}
