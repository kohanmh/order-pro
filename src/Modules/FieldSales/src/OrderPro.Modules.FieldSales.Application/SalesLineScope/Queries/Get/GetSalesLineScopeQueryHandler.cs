using OrderPro.Modules.FieldSales.Application.Visitors.Queries.Persistence;
using OrderPro.Modules.FieldSales.Application.SalesLines.Queries.Persistence;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Visitors;
using OrderPro.Modules.FieldSales.Domain.SalesLines;
using OrderPro.Modules.FieldSales.Domain.Visitors;

namespace OrderPro.Modules.FieldSales.Application.SalesLineScope.Queries.Get;

internal sealed class GetSalesLineScopeQueryHandler(
    IVisitorQueryRepository visitorProfiles,
    ISalesLineQueryRepository salesLines)
    : IQueryHandler<GetSalesLineScopeQuery, SalesLineScopeResponse>
{
    public async Task<Result<SalesLineScopeResponse>> Handle(
        GetSalesLineScopeQuery request,
        CancellationToken cancellationToken)
    {
        VisitorScopeRow? profile = await visitorProfiles.FindSubjectAsync(request.SubjectId, false, cancellationToken);
        if (profile is null || !profile.IsActive)
        {
            return new SalesLineScopeResponse(false, null, []);
        }

        if (!profile.SalesLineId.HasValue)
        {
            return new SalesLineScopeResponse(false, null, [])
            {
                VendorBranchId = profile.VendorBranchId
            };
        }

        SalesLineScopeRow? line = await salesLines.FindLineAsync(profile.SalesLineId.Value, cancellationToken);
        Guid? resolved = SalesLineAccessPolicy.ResolveLineId(true, true, profile.SalesLineId, line?.IsActive == true);
        if (!resolved.HasValue)
        {
            return new SalesLineScopeResponse(false, null, [])
            {
                VendorBranchId = profile.VendorBranchId
            };
        }

        Guid[] products = await salesLines.GetSalesLineScopeAsync(resolved.Value, cancellationToken);
        return products.Length == 0
            ? new SalesLineScopeResponse(false, resolved, [])
            {
                VendorBranchId = line!.VendorBranchId
            }
            : new SalesLineScopeResponse(true, resolved, products)
            {
                VendorBranchId = line!.VendorBranchId
            };
    }
}
