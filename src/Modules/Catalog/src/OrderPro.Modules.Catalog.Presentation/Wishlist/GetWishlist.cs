using System.Security.Claims;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using OrderPro.Modules.Catalog.Application.Wishlist.Queries.GetWishlist;

namespace OrderPro.Modules.Catalog.Presentation.Wishlist;

internal sealed class GetWishlist : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("catalog/wishlist", async (
            Guid? customerId,
            Guid? storeId,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(claims, out Guid userId))
            {
                return Results.Unauthorized();
            }

            var query = new GetWishlistQuery(
                UserId: userId,
                CustomerId: customerId ?? Guid.Empty,
                StoreId: storeId ?? Guid.Empty);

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
