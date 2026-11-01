using Microsoft.AspNetCore.Http;
using OrderPro.BuildingBlocks.Application.Authentication;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Pricing.Application.Abstractions.FieldSales;

namespace OrderPro.Modules.Pricing.Presentation.Quotes;

internal static class VisitorPricingScope
{
    public static async Task<Result<VisitorSalesScope?>> ResolveAsync(
        HttpContext httpContext,
        IVisitorSalesScopeClient client,
        CancellationToken cancellationToken)
    {
        if (!VisitorStoreSessionContract.TryRead(httpContext.User, out _))
        {
            return Result.Success<VisitorSalesScope?>(null);
        }

        Result<VisitorSalesScope> result = await client.GetAsync(cancellationToken);
        return result.IsFailure
            ? Result.Failure<VisitorSalesScope?>(result.Error)
            : Result.Success<VisitorSalesScope?>(result.Value);
    }
}
