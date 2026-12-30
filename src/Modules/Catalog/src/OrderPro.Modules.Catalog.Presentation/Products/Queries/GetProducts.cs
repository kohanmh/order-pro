using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using System.Security.Claims;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetProducts;
using OrderPro.BuildingBlocks.Application.Authentication;
using OrderPro.Modules.FieldSales.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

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
            [FromQuery] Guid[]? brandIds,
            [FromQuery] Guid[]? vendorIds,
            string? sortBy,
            string? sortDirection,
            Guid? customerId,
            Guid? storeId,
            Guid? sectionId,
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

            if (VisitorStoreSessionContract.TryRead(claims, out VisitorStoreSession scope)
                && (customerId != scope.CustomerId || storeId != scope.StoreId))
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

            var query = new GetProductsQuery(
                Page: page,
                PageSize: pageSize,
                SearchTerm: searchTerm ?? string.Empty,
                CategorySlug: category,
                SortBy: sortBy,
                SortDirection: sortDirection,
                CustomerId: customerId ?? Guid.Empty,
                StoreId: storeId ?? Guid.Empty,
                UserId: userId,
                VisitorProductIds: visitorScope.Value is { Restricted: true } restricted
                    ? restricted.ProductIds
                    : null,
                VisitorVendorBranchId: visitorScope.Value?.VendorBranchId,
                SectionId: sectionId,
                BrandIds: brandIds,
                VendorIds: vendorIds);

            Result<PaginatedResult<GetProductsItemResponse>> result =
                await sender.Send(query, cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CustomerCatalogRead)
        .Produces<Result<PaginatedResult<GetProductsItemResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Products);
    }
}
