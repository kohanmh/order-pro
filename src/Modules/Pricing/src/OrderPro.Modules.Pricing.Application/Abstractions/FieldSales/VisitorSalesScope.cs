using OrderPro.Modules.FieldSales.PublicApi;

namespace OrderPro.Modules.Pricing.Application.Abstractions.FieldSales;

public sealed record VisitorSalesScope(
    bool Restricted,
    Guid? SalesLineId,
    Guid? VendorBranchId,
    IReadOnlySet<Guid> ProductIds);

public static class VisitorPricingScope
{
    public static async Task<Result<VisitorSalesScope?>> ResolveAsync(
        bool isVisitorSession,
        Guid subjectId,
        IFieldSalesApi fieldSalesApi,
        CancellationToken cancellationToken = default)
    {
        if (!isVisitorSession)
        {
            return Result.Success<VisitorSalesScope?>(null);
        }

        if (subjectId == Guid.Empty)
        {
            return Result.Failure<VisitorSalesScope?>(PricingErrors.VisitorSalesScopeUnavailable);
        }

        FieldSalesVisitorScopeLookup lookup =
            await fieldSalesApi.GetVisitorSalesScopeAsync(subjectId, cancellationToken);

        if (lookup.Status != FieldSalesVisitorScopeStatus.Available || lookup.Scope is null)
        {
            return Result.Failure<VisitorSalesScope?>(PricingErrors.VisitorSalesScopeUnavailable);
        }

        FieldSalesVisitorScope scope = lookup.Scope;
        return new VisitorSalesScope(
            scope.Restricted,
            scope.SalesLineId,
            scope.VendorBranchId,
            scope.ProductIds);
    }

    public static async Task<Result<(Guid? VisitorVendorBranchId, IReadOnlySet<Guid>? VisitorProductIds)>> ResolveFiltersAsync(
        bool isVisitorSession,
        Guid subjectId,
        IFieldSalesApi fieldSalesApi,
        CancellationToken cancellationToken = default)
    {
        Result<VisitorSalesScope?> scope = await ResolveAsync(
            isVisitorSession,
            subjectId,
            fieldSalesApi,
            cancellationToken);
        if (scope.IsFailure)
        {
            return Result.Failure<(Guid?, IReadOnlySet<Guid>?)>(scope.Error);
        }

        if (scope.Value is null)
        {
            return (null, null);
        }

        IReadOnlySet<Guid>? productIds = scope.Value.Restricted ? scope.Value.ProductIds : null;
        return (scope.Value.VendorBranchId, productIds);
    }
}
