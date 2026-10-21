using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Operational.Queries.ListWebhooks;

internal sealed class ListOperationalWebhooksQueryHandler(IMarketingIntelRepository store)
    : IQueryHandler<ListOperationalWebhooksQuery, IReadOnlyList<OperationalRecord>>
{
    public async Task<Result<IReadOnlyList<OperationalRecord>>> Handle(
        ListOperationalWebhooksQuery request,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<OutboundWebhook> rows = await store.ListWebhooksAsync(cancellationToken);
        return rows
            .Select(item => new OperationalRecord(item.Id, "webhooks", item.Name, item.CreatedAtUtc))
            .ToArray();
    }
}
