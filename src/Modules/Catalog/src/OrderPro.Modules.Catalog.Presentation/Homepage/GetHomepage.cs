using System.Security.Claims;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Catalog.Application.Homepage.Queries.GetHomepage;
using OrderPro.BuildingBlocks.Application.Authentication;
using OrderPro.Modules.Catalog.Application.Abstractions.FieldSales;
using OrderPro.Modules.Catalog.Presentation.Products;
using OrderPro.Modules.Catalog.Application.Abstractions.Pricing;

namespace OrderPro.Modules.Catalog.Presentation.Homepage;

internal sealed class GetHomepage : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("catalog/homepage", async (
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

            var query = new GetHomepageQuery(
                CustomerId: customerId ?? Guid.Empty,
                StoreId: storeId ?? Guid.Empty,
                UserId: userId,
                VisitorVendorBranchId: visitorScope.Value?.VendorBranchId,
                VisitorProductIds: visitorScope.Value is { Restricted: true } restricted
                    ? restricted.ProductIds
                    : null);

            Result<IReadOnlyList<HomepageSectionResponse>> result =
                await sender.Send(query, cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CustomerCatalogRead)
        .Produces<Result<IReadOnlyList<HomepageSectionResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Homepage);
    }
}
