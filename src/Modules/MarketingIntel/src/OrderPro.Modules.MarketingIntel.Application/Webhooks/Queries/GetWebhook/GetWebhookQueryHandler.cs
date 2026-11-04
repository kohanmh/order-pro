using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Webhooks.Queries.ListWebhooks;

namespace OrderPro.Modules.MarketingIntel.Application.Webhooks.Queries.GetWebhook;

internal sealed class GetWebhookQueryHandler(IMarketingIntelRepository store) : IQueryHandler<GetWebhookQuery, ListedWebhook>
{
    public async Task<Result<ListedWebhook>> Handle(GetWebhookQuery request, CancellationToken cancellationToken)
    {
        OutboundWebhook? webhook = await store.GetWebhookAsync(request.Id, cancellationToken);
        return webhook is null
            ? Result.Failure<ListedWebhook>(MarketingIntelErrors.NotFound)
            : new ListedWebhook(webhook.Id, webhook.Name, webhook.Url, webhook.IsActive);
    }
}
