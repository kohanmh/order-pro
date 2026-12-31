using OrderPro.Modules.FieldSales.Application.SalesLines.Queries.Persistence;
using OrderPro.Modules.FieldSales.Application.Visitors.Queries.Persistence;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Visitors;
using OrderPro.Modules.FieldSales.Domain.SalesLines;
using OrderPro.Modules.FieldSales.Domain.Visitors;

namespace OrderPro.Modules.FieldSales.Application.EffectiveVendorBranch.Queries;

internal sealed class GetEffectiveVendorBranchQueryHandler(
    IVisitorQueryRepository visitorProfiles,
    ISalesLineQueryRepository salesLines)
    : IQueryHandler<GetEffectiveVendorBranchQuery, EffectiveVendorBranchResponse>
{
    public async Task<Result<EffectiveVendorBranchResponse>> Handle(
        GetEffectiveVendorBranchQuery request,
        CancellationToken cancellationToken)
    {
        VisitorScopeRow? profile = await visitorProfiles.FindSubjectAsync(request.SubjectId, false, cancellationToken);
        if (profile is null || !profile.IsActive)
        {
            return new EffectiveVendorBranchResponse(null);
        }

        Guid? lineBranch = null;
        if (profile.SalesLineId is Guid salesLineId)
        {
            SalesLineScopeRow? line = await salesLines.FindLineAsync(salesLineId, cancellationToken);
            if (line is { IsActive: true })
            {
                lineBranch = line.VendorBranchId;
            }
        }

        return new EffectiveVendorBranchResponse(lineBranch ?? profile.VendorBranchId);
    }
}
