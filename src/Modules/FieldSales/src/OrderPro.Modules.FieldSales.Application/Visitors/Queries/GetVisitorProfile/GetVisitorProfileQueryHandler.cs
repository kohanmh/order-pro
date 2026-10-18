using System;
using System.Collections.Generic;
using System.Text;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Domain.Visitors;

namespace OrderPro.Modules.FieldSales.Application.Visitors.Queries.GetVisitorProfile;

internal sealed class GetVisitorProfileQueryHandler(IVisitorProfileRepository visitorProfiles)
    : IQueryHandler<GetVisitorProfileQuery, VisitorMeResponse>
{
    public async Task<Result<VisitorMeResponse>> Handle(
        GetVisitorProfileQuery request,
        CancellationToken cancellationToken)
    {
        Result<VisitorProfile> visitor = await VisitorLookup.GetActiveAsync(
            visitorProfiles,
            request.SubjectId,
            cancellationToken);
        if (visitor.IsFailure)
        {
            return Result.Failure<VisitorMeResponse>(visitor.Error);
        }

        VisitorProfile profile = visitor.Value;
        return new VisitorMeResponse(
            profile.Id,
            profile.Code,
            profile.SupervisorId,
            profile.SalesLineId,
            profile.VendorBranchId);
    }
}
