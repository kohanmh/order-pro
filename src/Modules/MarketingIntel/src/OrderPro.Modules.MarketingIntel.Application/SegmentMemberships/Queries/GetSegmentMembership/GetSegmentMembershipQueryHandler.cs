using OrderPro.Modules.MarketingIntel.Application.SegmentMemberships.Queries;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.SegmentMemberships.Queries.GetSegmentMembership;

internal sealed class GetSegmentMembershipQueryHandler(ISegmentMembershipsQueryRepository queries)
    : IQueryHandler<GetSegmentMembershipQuery, SegmentMembershipResponse>
{
    public async Task<Result<SegmentMembershipResponse>> Handle(
        GetSegmentMembershipQuery request,
        CancellationToken cancellationToken)
    {
        SegmentMembershipResponse? row = await queries.GetSegmentMembershipAsync(request.Id, cancellationToken);

        return row is null
            ? Result.Failure<SegmentMembershipResponse>(MarketingIntelErrors.NotFound)
            : row;
    }
}
