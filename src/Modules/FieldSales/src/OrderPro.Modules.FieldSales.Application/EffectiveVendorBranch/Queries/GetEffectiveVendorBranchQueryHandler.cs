using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Visitors;
using OrderPro.Modules.FieldSales.Domain.SalesLines;
using OrderPro.Modules.FieldSales.Domain.Visitors;

namespace OrderPro.Modules.FieldSales.Application.EffectiveVendorBranch.Queries;

internal sealed class GetEffectiveVendorBranchQueryHandler(
    IVisitorProfileRepository visitorProfiles,
    ISalesLineRepository salesLines)
    : IQueryHandler<GetEffectiveVendorBranchQuery, EffectiveVendorBranchResponse>
{
    public async Task<Result<EffectiveVendorBranchResponse>> Handle(
        GetEffectiveVendorBranchQuery request,
        CancellationToken cancellationToken)
    {
        VisitorProfile? profile = await visitorProfiles.GetBySubjectAsync(request.SubjectId, cancellationToken);
        if (profile is null || !profile.IsActive)
        {
            return new EffectiveVendorBranchResponse(null);
        }

        Guid? lineBranch = null;
        if (profile.SalesLineId is Guid salesLineId)
        {
            SalesLine? line = await salesLines.GetAsync(salesLineId, cancellationToken);
            if (line is { IsActive: true })
            {
                lineBranch = line.VendorBranchId;
            }
        }

        return new EffectiveVendorBranchResponse(lineBranch ?? profile.VendorBranchId);
    }
}
