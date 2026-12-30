using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using System.Security.Claims;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetProduct;
using OrderPro.BuildingBlocks.Application.Authentication;
using OrderPro.Modules.FieldSales.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Catalog.Presentation.Products;

internal sealed class GetProduct : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("catalog/products/{id:guid}", async (
            Guid id,
            Guid? customerId,
            Guid? storeId,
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

            var query = new GetProductQuery(
                Id: id,
                CustomerId: customerId ?? Guid.Empty,
                StoreId: storeId ?? Guid.Empty,
                UserId: userId,
                VisitorProductIds: visitorScope.Value is { Restricted: true } restricted
                    ? restricted.ProductIds
                    : null,
                VisitorVendorBranchId: visitorScope.Value?.VendorBranchId);

            Result<GetProductItemResponse> result = await sender.Send(query, cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CustomerCatalogRead)
        .Produces<Result<GetProductItemResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Products);
    }
}
