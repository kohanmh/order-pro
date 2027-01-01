using OrderPro.BuildingBlocks.Application.Composition;
using MediatR;
using Microsoft.Extensions.Logging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.SalesLineScope.Queries.Get;
using OrderPro.Modules.FieldSales.Application.Visitors;
using OrderPro.Modules.FieldSales.PublicApi;

namespace OrderPro.Modules.FieldSales.Application.Visitors.PublicApi;

[ModulePublicApi(typeof(IFieldSalesApi))]
public sealed class FieldSalesApi(ISender sender, ILogger<FieldSalesApi> logger) : IFieldSalesApi
{
    public async Task<FieldSalesVisitorScopeLookup> GetVisitorSalesScopeAsync(
        Guid subjectId,
        CancellationToken cancellationToken = default)
    {
        if (subjectId == Guid.Empty)
        {
            return Unavailable();
        }

        Result<SalesLineScopeResponse> result = await sender.Send(
            new GetSalesLineScopeQuery(subjectId),
            cancellationToken);
        if (result.IsFailure)
        {
            if (logger.IsEnabled(LogLevel.Error))
            {
                logger.LogError(
                    "FieldSalesApi GetVisitorSalesScopeAsync failed: {ErrorCode} - {ErrorMessage}",
                    result.Error.Code,
                    result.Error.Description);
            }

            return Unavailable();
        }

        SalesLineScopeResponse scope = result.Value;
        return new FieldSalesVisitorScopeLookup(
            FieldSalesVisitorScopeStatus.Available,
            new FieldSalesVisitorScope(
                scope.Restricted,
                scope.SalesLineId,
                scope.VendorBranchId,
                scope.ProductIds.Where(id => id != Guid.Empty).ToHashSet()));
    }

    private static FieldSalesVisitorScopeLookup Unavailable() =>
        new(FieldSalesVisitorScopeStatus.Unavailable, null);
}
