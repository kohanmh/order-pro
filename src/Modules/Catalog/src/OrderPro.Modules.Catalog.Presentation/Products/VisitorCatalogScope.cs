using OrderPro.Modules.Catalog.Domain.Products;
using System.Security.Claims;
using OrderPro.BuildingBlocks.Application.Authentication;
using OrderPro.Modules.FieldSales.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Catalog.Presentation.Products;

internal static class VisitorCatalogScope
{
    public static async Task<Result<FieldSalesVisitorScope?>> ResolveAsync(
        ClaimsPrincipal claims,
        IFieldSalesApi fieldSalesApi,
        IPricingApi pricingApi,
        CancellationToken cancellationToken)
    {
        if (!VisitorStoreSessionContract.TryRead(claims, out _))
        {
            return Result.Success<FieldSalesVisitorScope?>(null);
        }

        if (!CurrentUser.TryGetId(claims, out Guid subjectId))
        {
            return Result.Failure<FieldSalesVisitorScope?>(ProductErrors.VisitorSalesScopeUnavailable);
        }

        FieldSalesVisitorScopeLookup lookup = await fieldSalesApi.GetVisitorSalesScopeAsync(
            subjectId,
            cancellationToken);
        if (lookup.Status != FieldSalesVisitorScopeStatus.Available || lookup.Scope is null)
        {
            return Result.Failure<FieldSalesVisitorScope?>(ProductErrors.VisitorSalesScopeUnavailable);
        }

        FieldSalesVisitorScope scope = lookup.Scope;
        if (scope.VendorBranchId is not Guid branchId)
        {
            return Result.Success<FieldSalesVisitorScope?>(scope);
        }

        PricingBranchProductIdsLookup branchProducts = await pricingApi.GetActiveProductIdsForBranchAsync(
            branchId,
            cancellationToken);
        if (!branchProducts.IsAvailable)
        {
            return Result.Failure<FieldSalesVisitorScope?>(ProductErrors.VendorCatalogUnavailable);
        }

        var allowed = branchProducts.ProductIds.ToHashSet();
        if (scope.Restricted)
        {
            allowed.IntersectWith(scope.ProductIds);
        }

        return Result.Success<FieldSalesVisitorScope?>(scope with
        {
            Restricted = true,
            ProductIds = allowed
        });
    }
}
