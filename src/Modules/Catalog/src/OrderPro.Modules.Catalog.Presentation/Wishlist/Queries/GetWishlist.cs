using System.Security.Claims;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.BuildingBlocks.Application.Authentication;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using OrderPro.Modules.Catalog.Application.Wishlist.Queries.GetWishlist;
using OrderPro.Modules.Catalog.Presentation.Products;
using OrderPro.Modules.FieldSales.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Catalog.Presentation.Wishlist;

internal sealed class GetWishlist : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("catalog/wishlist", async (
            Guid? customerId,
            Guid? storeId,
            string? searchTerm,
            ClaimsPrincipal claims,
            IFieldSalesApi fieldSalesApi,
            IPricingQueryApi pricingApi,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(claims, out Guid userId))
            {
                return Results.Unauthorized();
            }

            if (VisitorStoreSessionContract.TryRead(claims, out VisitorStoreSession session)
                && (customerId != session.CustomerId || storeId != session.StoreId))
            {
                return Results.Forbid();
            }

            Result<FieldSalesVisitorScope?> visitorScope = await VisitorCatalogScope.ResolveAsync(
                claims,
                fieldSalesApi,
                pricingApi,
                cancellationToken);
            if (visitorScope.IsFailure)
            {
                return ApiResults.Problem(visitorScope);
            }

            var query = new GetWishlistQuery(
                UserId: userId,
                CustomerId: customerId ?? Guid.Empty,
                StoreId: storeId ?? Guid.Empty,
                VisitorVendorBranchId: visitorScope.Value?.VendorBranchId,
                VisitorProductIds: visitorScope.Value is { Restricted: true } restricted
                    ? restricted.ProductIds
                    : null,
                SearchTerm: searchTerm ?? string.Empty);

            Result<IReadOnlyList<ProductCardResponse>> result =
                await sender.Send(query, cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CustomerWishlistWrite)
        .Produces<Result<IReadOnlyList<ProductCardResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Wishlist);
    }
}
