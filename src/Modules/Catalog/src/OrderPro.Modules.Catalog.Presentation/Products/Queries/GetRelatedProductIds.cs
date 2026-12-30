using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using System.Security.Claims;
using MediatR;
using OrderPro.BuildingBlocks.Application.Authentication;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetRelatedProductIds;
using OrderPro.Modules.FieldSales.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Catalog.Presentation.Products;

internal sealed class GetRelatedProductIds : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("catalog/products/{id:guid}/related", async (
            Guid id,
            Guid customerId,
            Guid storeId,
            int? limit,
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

            Result<IReadOnlyList<Guid>> result = await sender.Send(
                new GetRelatedProductIdsQuery(
                    id,
                    customerId,
                    storeId,
                    userId,
                    limit ?? 10,
                    visitorScope.Value?.VendorBranchId,
                    visitorScope.Value is { Restricted: true } restricted
                        ? restricted.ProductIds
                        : null),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CustomerCatalogRead)
        .Produces<IReadOnlyList<Guid>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Products);
    }
}
