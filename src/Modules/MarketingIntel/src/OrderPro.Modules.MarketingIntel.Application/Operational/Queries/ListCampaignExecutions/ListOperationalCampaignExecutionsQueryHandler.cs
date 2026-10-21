using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Operational.Queries.ListCampaignExecutions;

internal sealed class ListOperationalCampaignExecutionsQueryHandler(IMarketingIntelRepository store)
    : IQueryHandler<ListOperationalCampaignExecutionsQuery, IReadOnlyList<OperationalRecord>>
{
    public async Task<Result<IReadOnlyList<OperationalRecord>>> Handle(
        ListOperationalCampaignExecutionsQuery request,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<CampaignExecution> rows = await store.ListExecutionsAsync(cancellationToken);
        return rows
            .Select(item => new OperationalRecord(
                item.Id,
                "campaign-executions",
                string.IsNullOrWhiteSpace(item.SkipReason) ? item.Status.ToString() : $"{item.Status}:{item.SkipReason}",
                item.UpdatedAtUtc))
            .ToArray();
    }
}
