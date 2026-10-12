using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Http;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Catalog.Application.Wishlist.Queries.GetAdminWishlistItems;

namespace OrderPro.Modules.Catalog.Presentation.Wishlist;

internal sealed class GetAdminWishlistItems : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("catalog/admin/wishlist-items", async (
            int page,
            int pageSize,
            string? searchTerm,
            Guid? userId,
            Guid? productId,
            HttpContext httpContext,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            var query = new GetAdminWishlistItemsQuery(
                Page: page,
                PageSize: pageSize,
                SearchTerm: searchTerm ?? string.Empty,
                UserId: userId,
                ProductId: productId,
                AccessToken: Bearer(httpContext));

            Result<PaginatedResult<WishlistItemAdminResponse>> result =
                await sender.Send(query, cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ReadWishlist)
        .Produces<Result<PaginatedResult<WishlistItemAdminResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Wishlist);
    }

    private static string Bearer(HttpContext httpContext)
    {
        string raw = httpContext.Request.Headers.Authorization.ToString();
        const string prefix = "Bearer ";
        return raw.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            ? raw[prefix.Length..].Trim()
            : raw.Trim();
    }
}
