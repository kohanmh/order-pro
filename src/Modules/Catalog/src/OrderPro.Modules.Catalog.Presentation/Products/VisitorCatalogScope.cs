using System.Security.Claims;
using OrderPro.BuildingBlocks.Application.Authentication;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.FieldSales;
using OrderPro.Modules.Catalog.Application.Abstractions.Pricing;
using OrderPro.Modules.Catalog.Domain.Products;

namespace OrderPro.Modules.Catalog.Presentation.Products;

internal static class VisitorCatalogScope
{
    public static async Task<Result<VisitorSalesScope?>> ResolveAsync(
        ClaimsPrincipal claims,
        IVisitorSalesScopeClient client,
        IVendorProductCatalogClient vendorProducts,
        CancellationToken cancellationToken)
    {
        if (!VisitorStoreSessionContract.TryRead(claims, out _))
        {
            return Result.Success<VisitorSalesScope?>(null);
        }

        Result<VisitorSalesScope> result = await client.GetAsync(cancellationToken);
        if (result.IsFailure)
        {
            return Result.Failure<VisitorSalesScope?>(result.Error);
        }

        VisitorSalesScope scope = result.Value;
        if (scope.VendorBranchId is not Guid branchId)
        {
            return Result.Success<VisitorSalesScope?>(scope);
        }

        Result<IReadOnlyList<Guid>> branchProducts = await vendorProducts.GetBranchProductIdsAsync(
            branchId,
            cancellationToken);
        if (branchProducts.IsFailure)
        {
            return Result.Failure<VisitorSalesScope?>(ProductErrors.VendorCatalogUnavailable);
        }

        var allowed = branchProducts.Value.ToHashSet();
        if (scope.Restricted)
        {
            allowed.IntersectWith(scope.ProductIds);
        }

        return Result.Success<VisitorSalesScope?>(scope with
        {
            Restricted = true,
            ProductIds = allowed
        });
    }
}
