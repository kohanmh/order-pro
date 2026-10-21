using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Operational.Queries.ListSegmentMemberships;

internal sealed class ListOperationalSegmentMembershipsQueryHandler(IMarketingIntelRepository store)
    : IQueryHandler<ListOperationalSegmentMembershipsQuery, IReadOnlyList<OperationalRecord>>
{
    public async Task<Result<IReadOnlyList<OperationalRecord>>> Handle(
        ListOperationalSegmentMembershipsQuery request,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<SegmentMembership> rows = await store.ListAllMembershipsAsync(cancellationToken);
        return rows
            .Select(item => new OperationalRecord(item.Id, "segment-memberships", item.UserId.ToString("D"), item.AddedAtUtc))
            .ToArray();
    }
}
