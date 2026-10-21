using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Operational.Queries.ListCampaignAssignments;

internal sealed class ListOperationalCampaignAssignmentsQueryHandler(IMarketingIntelRepository store)
    : IQueryHandler<ListOperationalCampaignAssignmentsQuery, IReadOnlyList<OperationalRecord>>
{
    public async Task<Result<IReadOnlyList<OperationalRecord>>> Handle(
        ListOperationalCampaignAssignmentsQuery request,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<CampaignAssignment> rows = await store.ListAllAssignmentsAsync(cancellationToken);
        return rows
            .Select(item => new OperationalRecord(item.Id, "campaign-assignments", item.UserId.ToString("D"), item.CreatedAtUtc))
            .ToArray();
    }
}
