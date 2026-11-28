using System.Security.Claims;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Catalog.Application.Products.Queries.SearchProductByBarcode;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using OrderPro.BuildingBlocks.Application.Authentication;
using OrderPro.Modules.Catalog.Application.Abstractions.FieldSales;
using OrderPro.Modules.Catalog.Application.Abstractions.Pricing;

namespace OrderPro.Modules.Catalog.Presentation.Products;

internal sealed class SearchProductByBarcode : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("catalog/barcode-search", async (
            string? barcode,
            Guid? customerId,
            Guid? storeId,
            ClaimsPrincipal claims,
            IVisitorSalesScopeClient visitorScopeClient,
            IVendorProductCatalogClient vendorProducts,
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

            Result<VisitorSalesScope?> visitorScope = await VisitorCatalogScope.ResolveAsync(
                claims,
                visitorScopeClient,
                vendorProducts,
                cancellationToken);
            if (visitorScope.IsFailure)
            {
                return ApiResults.Problem(visitorScope);
            }

            var query = new SearchProductByBarcodeQuery(
                Barcode: barcode ?? string.Empty,
                CustomerId: customerId ?? Guid.Empty,
                StoreId: storeId ?? Guid.Empty,
                UserId: userId,
                VisitorProductIds: visitorScope.Value is { Restricted: true } restricted
                    ? restricted.ProductIds
                    : null,
                VisitorVendorBranchId: visitorScope.Value?.VendorBranchId);

            Result<ProductCardResponse> result = await sender.Send(query, cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CustomerCatalogRead)
        .Produces<Result<ProductCardResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Products);
    }
}
