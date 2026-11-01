using System.Security.Claims;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetProducts;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using OrderPro.BuildingBlocks.Application.Authentication;

namespace OrderPro.Modules.Catalog.Presentation.Products;

internal sealed class GetProducts : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("catalog/products", async (
            int page,
            int pageSize,
            string? searchTerm,
            string? category,
            string? brand,
            Guid? vendorId,
            string? sortBy,
            string? sortDirection,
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

            if (VisitorStoreSessionContract.TryRead(claims, out VisitorStoreSession scope)
                && (customerId != scope.CustomerId || storeId != scope.StoreId))
            {
                return Results.Forbid();
            }

            var query = new GetProductsQuery(
                Page: page,
                PageSize: pageSize,
                SearchTerm: searchTerm ?? string.Empty,
                CategorySlug: category,
                BrandSlug: brand,
                VendorId: vendorId,
                SortBy: sortBy,
                SortDirection: sortDirection,
                CustomerId: customerId ?? Guid.Empty,
                StoreId: storeId ?? Guid.Empty,
                UserId: userId);

            Result<PaginatedResult<ProductCardResponse>> result =
                await sender.Send(query, cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .Produces<Result<PaginatedResult<ProductCardResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Products);
    }
}
