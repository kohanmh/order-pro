using OrderPro.Modules.MarketingIntel.Application.SegmentMemberships.Queries;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Operational.Queries.ListSegmentMemberships;

internal sealed class ListOperationalSegmentMembershipsQueryHandler(ISegmentMembershipsQueryRepository queries)
    : IQueryHandler<ListOperationalSegmentMembershipsQuery, IReadOnlyList<OperationalRecord>>
{
    public async Task<Result<IReadOnlyList<OperationalRecord>>> Handle(
        ListOperationalSegmentMembershipsQuery request,
        CancellationToken cancellationToken)
    {
        return Result.Success(await queries.ListOperationalMembershipsAsync(cancellationToken));
    }
}
