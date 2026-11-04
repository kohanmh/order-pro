using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Webhooks.Queries.ListWebhooks;

internal sealed class ListWebhooksQueryHandler(IMarketingIntelRepository store)
    : IQueryHandler<ListWebhooksQuery, IReadOnlyList<ListedWebhook>>
{
    public async Task<Result<IReadOnlyList<ListedWebhook>>> Handle(ListWebhooksQuery request, CancellationToken cancellationToken)
    {
        IReadOnlyList<OutboundWebhook> rows = await store.ListWebhooksAsync(cancellationToken);
        return rows.Select(item => new ListedWebhook(item.Id, item.Name, item.Url, item.IsActive)).ToArray();
    }
}
